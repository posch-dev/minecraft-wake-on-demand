import { describe, expect, it } from "vitest";

import { changedKeys, describeChanges, newDraft, plainFailure, toDraft, toEdits, topicOn, TOPICS, withTopic, type Hook } from "./webhooks";

const hook = (url: string): Hook => ({ enabled: true, url, format: "discord", style: "emoji", token: "", fields: ["who"], events: ["player_join"], players: [] });

describe("webhook changes", () => {
  const opened = [hook("https://example.org/a"), hook("https://example.org/b")];

  it("names only what was touched", () => {
    const [a, b] = toEdits(opened);
    expect(describeChanges(opened, [a, b])).toEqual([]);
    expect(describeChanges(opened, [b])).toEqual(["Webhook 1: deleted"]);
    expect(describeChanges(opened, [a, { ...b, now: { ...b.now, players: "Gronkh" } }, { was: null, now: a.now }])).toEqual(["Webhook 2: Players:  -> Gronkh", "Webhook 3: added"]);
  });
});

describe("webhook topics", () => {
  const fresh = newDraft(["who", "version", "ip"]);

  it("starts small, without sleep and without version or IP", () => {
    expect(fresh.events.length).toBeLessThan(15);
    expect(topicOn(fresh.events, TOPICS.find((t) => t.id === "wake")!)).toBe(true);
    expect(topicOn(fresh.events, TOPICS.find((t) => t.id === "sleep")!)).toBe(false);
    expect(fresh.fields).toEqual(["who"]);
  });

  it("switches a topic without touching other events", () => {
    const sleep = TOPICS.find((t) => t.id === "sleep")!;
    const on = withTopic([...fresh.events, "backup_done"], sleep, true);
    expect(topicOn(on, sleep)).toBe(true);
    expect(withTopic(on, sleep, false)).toEqual(fresh.events.concat("backup_done"));
  });

  it("marks what differs", () => {
    const was = toDraft(hook("https://example.org/a"));
    expect([...changedKeys(was, { ...was, url: "https://example.org/b" })]).toEqual(["url"]);
    expect(changedKeys(undefined, was).has("events")).toBe(true);
  });

  it("says a failure in words", () => {
    expect(plainFailure("HTTP 404")).toContain("does not know");
    expect(plainFailure("NameResolutionError")).toContain("not found");
    expect(plainFailure("weird")).toContain("weird");
  });
});
