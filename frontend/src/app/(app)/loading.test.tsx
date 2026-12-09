// @vitest-environment jsdom

import { afterEach, describe, expect, it } from "vitest";
import { cleanup, render } from "@testing-library/react";
import Loading from "./loading";

afterEach(cleanup);

describe("route loading boundary", () => {
  it("renders content only, without a second full-height shell", () => {
    const { container } = render(<Loading />);

    expect(container.querySelector(".h-dvh")).toBeNull();
    expect(container.querySelectorAll(".shimmer").length).toBeGreaterThan(0);
  });
});
