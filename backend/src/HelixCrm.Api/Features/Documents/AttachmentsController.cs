using System.Security.Cryptography;
using HelixCrm.Api.Common;
using HelixCrm.Api.Data;
using HelixCrm.Api.Domain;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HelixCrm.Api.Features.Documents;

[ApiController]
[Route("api/v1/attachments")]
public class AttachmentsController(
    HelixDbContext db,
    ITenantProvider tenant,
    IWebHostEnvironment env,
    IConfiguration config) : ControllerBase
{
    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".pdf", ".png", ".jpg", ".jpeg", ".gif", ".webp", ".svg",
        ".doc", ".docx", ".xls", ".xlsx", ".csv", ".txt", ".md", ".zip"
    };

    private static readonly string[] AllowedRelatedTypes =
        [EntityTypes.Account, EntityTypes.Contact, EntityTypes.Lead, EntityTypes.Deal, EntityTypes.Ticket, "Quote", "Invoice", "Order"];

    public record AttachmentDto(
        Guid Id,
        string RelatedType,
        Guid RelatedId,
        string FileName,
        string ContentType,
        long SizeBytes,
        bool IsPublicPortalVisible,
        DateTime CreatedAt);

    [HttpGet]
    public async Task<ActionResult<List<AttachmentDto>>> List(
        [FromQuery] string relatedType,
        [FromQuery] Guid relatedId)
    {
        var type = NormalizeRelatedType(relatedType);
        var items = await db.Attachments.AsNoTracking()
            .Where(a => a.RelatedType == type && a.RelatedId == relatedId)
            .OrderByDescending(a => a.CreatedAt)
            .Select(a => new AttachmentDto(
                a.Id, a.RelatedType, a.RelatedId, a.FileName,
                a.ContentType, a.SizeBytes, a.IsPublicPortalVisible, a.CreatedAt))
            .ToListAsync();

        return Ok(items);
    }

    [HttpPost]
    [RequestSizeLimit(25_000_000)]
    public async Task<ActionResult<AttachmentDto>> Upload(
        [FromForm] string relatedType,
        [FromForm] Guid relatedId,
        [FromForm] bool isPublicPortalVisible,
        IFormFile file)
    {
        var type = NormalizeRelatedType(relatedType);
        if (file is null || file.Length == 0)
            throw new ApiException(400, "Please attach a non-empty file.");

        var maxBytes = config.GetValue("Storage:MaxAttachmentBytes", 20 * 1024 * 1024);
        if (file.Length > maxBytes)
            throw new ApiException(400, $"File exceeds maximum size of {maxBytes / (1024 * 1024)} MB.");

        var originalName = Path.GetFileName(file.FileName).Clean(240);
        if (originalName.Length == 0) originalName = "document";

        var ext = Path.GetExtension(originalName);
        if (string.IsNullOrEmpty(ext) || !AllowedExtensions.Contains(ext))
            throw new ApiException(400, $"File extension '{ext}' is not permitted.");

        var orgId = tenant.OrganizationId;
        var root = ResolveStorageRoot();
        var orgDir = Path.Combine(root, orgId.ToString("N"));
        Directory.CreateDirectory(orgDir);

        var storageKey = $"{Guid.NewGuid():N}{ext.ToLowerInvariant()}";
        var fullPath = Path.Combine(orgDir, storageKey);

        string sha256;
        await using (var stream = System.IO.File.Create(fullPath))
        {
            await file.CopyToAsync(stream);
        }
        await using (var readStream = System.IO.File.OpenRead(fullPath))
        {
            var hashBytes = await SHA256.HashDataAsync(readStream);
            sha256 = Convert.ToHexString(hashBytes).ToLowerInvariant();
        }

        var attachment = new Attachment
        {
            OrganizationId = orgId,
            RelatedType = type,
            RelatedId = relatedId,
            FileName = originalName,
            ContentType = string.IsNullOrWhiteSpace(file.ContentType) ? "application/octet-stream" : file.ContentType.Clean(160),
            SizeBytes = file.Length,
            StorageProvider = "Local",
            StorageKey = $"{orgId:N}/{storageKey}",
            Sha256Hash = sha256,
            IsPublicPortalVisible = isPublicPortalVisible
        };

        db.Attachments.Add(attachment);
        await db.SaveChangesAsync();

        return CreatedAtAction(nameof(Download), new { id = attachment.Id }, new AttachmentDto(
            attachment.Id, attachment.RelatedType, attachment.RelatedId, attachment.FileName,
            attachment.ContentType, attachment.SizeBytes, attachment.IsPublicPortalVisible, attachment.CreatedAt));
    }

    [HttpGet("{id:guid}/download")]
    public async Task<IActionResult> Download(Guid id, [FromQuery] bool inline = false)
    {
        var item = await db.Attachments.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id)
            ?? throw new ApiException(404, "Attachment not found.");

        var root = ResolveStorageRoot();
        var fullPath = Path.GetFullPath(Path.Combine(root, item.StorageKey.Replace('/', Path.DirectorySeparatorChar)));
        if (!fullPath.StartsWith(Path.GetFullPath(root), StringComparison.OrdinalIgnoreCase) || !System.IO.File.Exists(fullPath))
            throw new ApiException(404, "Attachment file is missing from storage.");

        var stream = System.IO.File.OpenRead(fullPath);
        if (inline)
            return File(stream, item.ContentType);

        return File(stream, item.ContentType, item.FileName);
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id)
    {
        var item = await db.Attachments.FirstOrDefaultAsync(a => a.Id == id)
            ?? throw new ApiException(404, "Attachment not found.");

        item.IsDeleted = true;
        await db.SaveChangesAsync();
        return NoContent();
    }

    private string ResolveStorageRoot()
    {
        var configured = config["Storage:AttachmentsPath"];
        return !string.IsNullOrWhiteSpace(configured)
            ? configured
            : Path.Combine(env.ContentRootPath, ".uploads");
    }

    private static string NormalizeRelatedType(string? value)
    {
        var match = AllowedRelatedTypes.FirstOrDefault(t => string.Equals(t, value?.Trim(), StringComparison.OrdinalIgnoreCase));
        return match ?? throw new ApiException(400, "Unsupported related record type.");
    }
}
