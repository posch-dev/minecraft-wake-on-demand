import { renderToStaticMarkup } from "react-dom/server";
import { describe, expect, it } from "vitest";

import type { Setup } from "@/lib/useSetup";

import { SaveStep } from "./SaveStep";

const html = (s: Partial<Setup>) => renderToStaticMarkup(<SaveStep s={{ report: { summary: [], lines: [] }, password: "", repeat: "", ...s } as unknown as Setup} />);

describe("SaveStep", () => {
  it("keeps both password fields while typing after a reload", () => {
    for (const password of ["", "a", "long enough"]) expect(html({ restored: true, password }).match(/type="password"/g)).toHaveLength(2);
  });

  it("asks for no password without a reload", () => expect(html({ restored: false })).not.toContain('type="password"'));
});
