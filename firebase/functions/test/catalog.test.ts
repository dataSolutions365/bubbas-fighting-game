// The shop's prices live in two places: the game (ShopCatalog.cs) shows them,
// and firestore.rules charges them. This keeps the two in step.
import { readFileSync } from "node:fs";
import { createRequire } from "node:module";
import { join } from "node:path";
import { describe, expect, it } from "vitest";

const root = join(__dirname, "..", "..", "..");
const rules = readFileSync(join(root, "firebase", "firestore.rules"), "utf8");
const cs = readFileSync(join(root, "game", "Assets", "Scripts", "Backend", "ShopCatalog.cs"), "utf8");
const bridge = createRequire(import.meta.url)(join(root, "game", "Web", "bubba-firebase.js"));

function rulesPrices(): Record<string, number> {
  const body = rules.match(/function price\(id\) \{([\s\S]*?)\}\.get\(id, -1\)/)![1];
  return Object.fromEntries([...body.matchAll(/'([a-z-]+)':\s*(\d+)/g)].map((m) => [m[1], Number(m[2])]));
}

function gamePrices(): Record<string, number> {
  const out: Record<string, number> = {};
  for (const m of cs.matchAll(/id = "([a-z-]+)".*?cost = (\d+)/g)) out[m[1]] = Number(m[2]);
  for (const m of cs.matchAll(/Weapon\("([a-z-]+)", "[^"]+", (\d+)/g)) out[m[1]] = Number(m[2]);
  for (const m of cs.matchAll(/Fighter\("([a-z-]+)", "[^"]+", (\d+)\)/g)) out[`fighter-${m[1]}`] = Number(m[2]);
  return out;
}

describe("shop catalog", () => {
  it("charges in the rules exactly what the game shows", () => {
    expect(Object.keys(gamePrices()).length).toBeGreaterThan(20);
    expect(rulesPrices()).toEqual(gamePrices());
  });

  it("gives new players the same starter items everywhere", () => {
    const fromRules = rules.match(/function starterItems\(\) \{\s*return \[([\s\S]*?)\];/)![1]
      .match(/'([a-z-]+)'/g)!.map((s) => s.slice(1, -1));
    const fromGame = cs.match(/StarterItems = \{([^}]*)\}/)![1].match(/"([a-z-]+)"/g)!.map((s) => s.slice(1, -1));
    expect(fromGame).toEqual(fromRules);
    expect(bridge.ECONOMY.starterItems).toEqual(fromRules);
  });

  it("names the same owner user IDs in the rules and the game", () => {
    const list = (text: string) => text.match(/'([^']+)'|"([^"]+)"/g)!.map((q) => q.slice(1, -1));
    const fromRules = list(rules.match(/function ownerUids\(\) \{\s*return \[([^\]]*)\];/)![1]);
    const session = readFileSync(join(root, "game", "Assets", "Scripts", "Backend", "GameSession.cs"), "utf8");
    const fromGame = list(session.match(/OwnerUids = \{([^}]*)\}/)![1]);
    expect(fromGame).toEqual(fromRules);
    expect(fromRules.length).toBeGreaterThan(0);
  });

  it("frees the same fighters in the rules and the web save", () => {
    const fromRules = rules.match(/function freeFighters\(\) \{ return \[([^\]]*)\]; \}/)![1]
      .match(/'([a-z-]+)'/g)!.map((s) => s.slice(1, -1));
    expect(bridge.ECONOMY.freeFighters).toEqual(fromRules);
    // Every other fighter is sold in the shop.
    expect(fromRules).toEqual(["gorilla", "hedgehog"]);
  });

  it("writes the day the same way the rules do", () => {
    expect(bridge.utcDay(Date.UTC(2026, 11, 9, 23, 59))).toBe("2026-12-9");
    expect(bridge.utcDay(Date.UTC(2027, 0, 1, 0, 0))).toBe("2027-1-1");
  });
});
