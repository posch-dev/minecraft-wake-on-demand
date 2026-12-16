import { renderToStaticMarkup } from "react-dom/server";
import { expect, it } from "vitest";

import { SettingList } from "./SettingList";

it("puts what depends on a setting right below it, also over two steps, and drops nobody", () => {
  const items = [{ id: "web" }, { id: "other" }, { id: "reach", under: "web" }, { id: "password", under: "reach" }, { id: "alone", under: "elsewhere" }].map((i) => ({ kind: "check", ...i }));
  const html = renderToStaticMarkup(<SettingList items={items} row={(i) => i.id + " "} />);
  expect(html.replaceAll(/<[^>]+>/g, "").trim().split(" ")).toEqual(["web", "reach", "password", "other", "alone"]);
});
