import { WorkspaceProvider } from "@/components/shell/workspace-provider";
import { AppShell } from "@/components/shell/app-shell";
import { MoneyProvider } from "@/lib/money";

export default function AppLayout({ children }: LayoutProps<"/">) {
  return (
    <WorkspaceProvider>
      <MoneyProvider>
        <AppShell>{children}</AppShell>
      </MoneyProvider>
    </WorkspaceProvider>
  );
}
