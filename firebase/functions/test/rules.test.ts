// Firestore security rules tests, using the same save code the web game runs
// (game/Web/bubba-firebase.js). Needs the Firestore emulator:
//   npm run test:rules
import { readFileSync } from "node:fs";
import { createRequire } from "node:module";
import { join } from "node:path";
import {
  assertFails,
  assertSucceeds,
  initializeTestEnvironment,
  RulesTestEnvironment,
} from "@firebase/rules-unit-testing";
import * as fs from "firebase/firestore";
import { doc, getDoc, setDoc, Timestamp, updateDoc } from "firebase/firestore";
import { afterAll, beforeAll, beforeEach, describe, expect, it } from "vitest";

const require = createRequire(import.meta.url);
const bridge = require(join(__dirname, "..", "..", "..", "game", "Web", "bubba-firebase.js"));

const emulator = process.env.FIRESTORE_EMULATOR_HOST;
// The real owner's user ID is swapped for this one in the test copy of the rules.
const OWNER = "owner-test-uid";
let env: RulesTestEnvironment;

describe.skipIf(!emulator)("firestore.rules", () => {
  beforeAll(async () => {
    const [host, port] = emulator!.split(":");
    env = await initializeTestEnvironment({
      projectId: "demo-bubba",
      firestore: {
        host,
        port: Number(port),
        rules: readFileSync(join(__dirname, "..", "..", "firestore.rules"), "utf8")
          .replace(/function ownerUids\(\) \{\s*return \[[^\]]*\];/, `function ownerUids() { return ['${OWNER}'];`),
      },
    });
  });

  afterAll(() => env?.cleanup());

  beforeEach(() => env.clearFirestore());

  const db = (uid: string) => env.authenticatedContext(uid).firestore();
  // eslint-disable-next-line @typescript-eslint/no-explicit-any
  const store = (uid: string): any => bridge.createStore(fs, db(uid), uid);
  const ref = (uid: string, as = uid) => doc(db(as), "players", uid);

  /** Pretends the open match started this many seconds ago. */
  async function backdateMatch(uid: string, seconds: number) {
    await env.withSecurityRulesDisabled(async (ctx) => {
      const r = doc(ctx.firestore(), "players", uid);
      const snap = await getDoc(r);
      const m = snap.get("match");
      await updateDoc(r, { match: { ...m, startedAt: Timestamp.fromMillis(Date.now() - seconds * 1000) } });
    });
  }

  async function setCoins(uid: string, fields: Record<string, unknown>) {
    await env.withSecurityRulesDisabled(async (ctx) => {
      await updateDoc(doc(ctx.firestore(), "players", uid), fields);
    });
  }

  it("creates a new player with 100 coins and the starter specials", async () => {
    const p = await store("alice").ensure("gorilla");
    expect(p.fightPoints).toBe(100);
    expect(p.owned).toContain("arena-smash");
    // A second launch just loads it.
    expect((await store("alice").ensure("dino")).selectedFighter).toBe("gorilla");
  });

  it("won't let anyone start with extra coins, premium, or items", async () => {
    const base = {
      displayName: "Fighter", fightPoints: 100, isPremium: false, selectedFighter: "gorilla",
      equippedAbilities: [], equippedWeapons: [], dailyDay: "", dailyEarned: 0,
      owned: bridge.ECONOMY.starterItems, createdAt: fs.serverTimestamp(),
    };
    await assertFails(setDoc(ref("alice"), { ...base, fightPoints: 99999 }));
    await assertFails(setDoc(ref("alice"), { ...base, isPremium: true }));
    await assertFails(setDoc(ref("alice"), { ...base, owned: [...base.owned, "frenzy"] }));
    await assertFails(setDoc(ref("bob", "alice"), base));
    await assertSucceeds(setDoc(ref("alice"), base));
  });

  it("only lets players read their own save", async () => {
    await store("alice").ensure();
    await assertSucceeds(getDoc(ref("alice")));
    await assertFails(getDoc(ref("alice", "bob")));
    await assertFails(updateDoc(ref("alice", "bob"), { displayName: "Hacked" }));
  });

  it("saves fighter and loadout, but only with items you own", async () => {
    await store("alice").ensure();
    await assertSucceeds(store("alice").settings({ selectedFighter: "hedgehog", equippedAbilities: ["punch-flurry", "roar"] }));
    await assertFails(updateDoc(ref("alice"), { equippedAbilities: ["frenzy"] }));
    await assertFails(updateDoc(ref("alice"), { equippedWeapons: ["iron-hammer"] }));
    await assertFails(updateDoc(ref("alice"), { equippedAbilities: ["roar", "pounce", "whirlwind"] }));
    await assertFails(updateDoc(ref("alice"), { displayName: "" }));
  });

  it("blocks free coins and premium", async () => {
    await store("alice").ensure();
    await assertFails(updateDoc(ref("alice"), { fightPoints: 999999 }));
    await assertFails(updateDoc(ref("alice"), { isPremium: true }));
    await assertFails(updateDoc(ref("alice"), { displayName: "x", fightPoints: 5000 }));
    await assertFails(updateDoc(ref("alice"), { owned: [...bridge.ECONOMY.starterItems, "iron-hammer"] }));
  });

  it("buys a weapon for exactly its price", async () => {
    await store("alice").ensure();
    await setCoins("alice", { fightPoints: 200 });
    const p = await store("alice").buy("iron-hammer", 150);
    expect(p.fightPoints).toBe(50);
    expect((await getDoc(ref("alice"))).get("owned")).toContain("iron-hammer");
    await assertSucceeds(store("alice").settings({ equippedWeapons: ["iron-hammer"] }));
  });

  it("unlocks a fighter for 400 points", async () => {
    await store("alice").ensure();
    await setCoins("alice", { fightPoints: 450 });
    await assertFails(store("alice").buy("fighter-dino", 100));
    expect((await store("alice").buy("fighter-dino", 400)).fightPoints).toBe(50);
    await assertSucceeds(store("alice").settings({ displayName: "bubba_kid1" }));
  });

  it("rejects a cheap price, a second copy, a premium item, or going below zero", async () => {
    await store("alice").ensure();
    await assertFails(store("alice").buy("iron-hammer", 1)); // rules know the real price
    // Only 100 coins: the game says so, and a direct write is refused too.
    await expect(store("alice").buy("iron-hammer", 150)).rejects.toThrow("Not enough coins.");
    await assertFails(updateDoc(ref("alice"), {
      fightPoints: -50, owned: [...bridge.ECONOMY.starterItems, "iron-hammer"], lastBuy: "iron-hammer",
    }));
    await setCoins("alice", { fightPoints: 1000 });
    await assertFails(store("alice").buy("frenzy", 250)); // premium only
    await assertFails(store("alice").buy("not-a-thing", 0));
    await store("alice").buy("charge", 80);
    const owned = (await getDoc(ref("alice"))).get("owned");
    await assertFails(updateDoc(ref("alice"), { fightPoints: 840, owned: [...owned, "charge"], lastBuy: "charge" }));
    // Buying while also dropping something you own.
    await assertFails(updateDoc(ref("alice"), { fightPoints: 770, owned: ["thick-hide"], lastBuy: "thick-hide" }));
  });

  it("won't pick or fight as a fighter you haven't unlocked", async () => {
    await store("alice").ensure();
    await assertFails(store("alice").settings({ selectedFighter: "dino" }));
    await assertFails(store("alice").settings({ selectedFighter: "megaton" }));
    await assertFails(store("alice").start("m1", "dino", "gorilla"));
    await assertFails(store("alice").start("m1", "not-a-fighter", "gorilla"));
    // A match record has to say who is fighting.
    await assertFails(updateDoc(ref("alice"), { match: { id: "m1", startedAt: fs.serverTimestamp(), open: true } }));
    await assertSucceeds(store("alice").start("m1", "hedgehog", "dino"));

    // A brand-new save can't start on a locked fighter either; the game falls back to the gorilla.
    expect((await store("bob").ensure("warrior")).selectedFighter).toBe("gorilla");

    await setCoins("alice", { fightPoints: 450 });
    await store("alice").buy("fighter-dino", 400);
    await assertSucceeds(store("alice").settings({ selectedFighter: "dino" }));
    await assertSucceeds(store("alice").start("m2", "dino", "gorilla"));
  });

  it("lets an old save keep a fighter it picked before the check", async () => {
    await store("alice").ensure();
    await setCoins("alice", { selectedFighter: "dino" });
    await assertSucceeds(store("alice").settings({ displayName: "Bubba" }));
  });

  it("pays 100 coins for a win once the match has run 40 seconds", async () => {
    await store("alice").ensure();
    await store("alice").start("m1", "gorilla", "hedgehog");
    await backdateMatch("alice", 45);
    const r = await store("alice").finish("win");
    expect(r).toMatchObject({ pointsAwarded: 100, fightPoints: 200, reason: "ok" });
    // The same match can't pay twice.
    await expect(store("alice").finish("win")).rejects.toThrow();
    // The record keeps who fought.
    expect((await getDoc(ref("alice"))).get("match")).toMatchObject({ fighter: "gorilla", opponent: "hedgehog", open: false });
  });

  it("needs 40 seconds for a win but 20 for a loss", async () => {
    await store("alice").ensure();
    await store("alice").start("m1", "gorilla", "hedgehog");
    await backdateMatch("alice", 30);
    expect(await store("alice").finish("win")).toMatchObject({ pointsAwarded: 0, reason: "too-short" });

    await store("alice").start("m2", "gorilla", "hedgehog");
    await backdateMatch("alice", 30);
    const m = (await getDoc(ref("alice"))).get("match");
    const day = bridge.utcDay(Date.now());
    await assertFails(updateDoc(ref("alice"), {
      match: { ...m, open: false }, fightPoints: 200, dailyDay: day, dailyEarned: 100, lastResult: "win",
    }));
    // Changing who fought while closing it is refused too.
    await assertFails(updateDoc(ref("alice"), {
      match: { ...m, open: false, fighter: "dino" }, fightPoints: 125, dailyDay: day, dailyEarned: 25, lastResult: "loss",
    }));
    expect(await store("alice").finish("loss")).toMatchObject({ pointsAwarded: 25, reason: "ok" });
  });

  it("pays nothing for a match that was too short, and can't be forced to", async () => {
    await store("alice").ensure();
    await store("alice").start("m1");
    const r = await store("alice").finish("win");
    expect(r).toMatchObject({ pointsAwarded: 0, fightPoints: 100, reason: "too-short" });

    await store("alice").start("m2");
    const snap = await getDoc(ref("alice"));
    const m = snap.get("match");
    await assertFails(updateDoc(ref("alice"), {
      match: { ...m, open: false }, fightPoints: 200, dailyDay: bridge.utcDay(Date.now()),
      dailyEarned: 100, lastResult: "win",
    }));
  });

  it("can't claim more than a win pays, or fake when the match started", async () => {
    await store("alice").ensure();
    await assertFails(updateDoc(ref("alice"), { match: { id: "x", startedAt: Timestamp.fromMillis(0), open: true } }));
    await store("alice").start("m1");
    await backdateMatch("alice", 60);
    const m = (await getDoc(ref("alice"))).get("match");
    await assertFails(updateDoc(ref("alice"), {
      match: { ...m, open: false }, fightPoints: 300, dailyDay: bridge.utcDay(Date.now()),
      dailyEarned: 200, lastResult: "win",
    }));
  });

  it("stops at the daily limit", async () => {
    await store("alice").ensure();
    await setCoins("alice", { dailyDay: bridge.utcDay(Date.now()), dailyEarned: 960 });
    await store("alice").start("m1");
    await backdateMatch("alice", 45);
    const r = await store("alice").finish("win");
    expect(r).toMatchObject({ pointsAwarded: 40, reason: "daily-cap" });
  });

  it("closes the match with no coins if the clocks disagree", async () => {
    await store("alice").ensure();
    await store("alice").start("m1");
    // The browser's clock runs a minute fast; the server says only a moment passed.
    const r = await store("alice").finish("win", Date.now() + 60_000);
    expect(r).toMatchObject({ pointsAwarded: 0, fightPoints: 100, reason: "not-saved" });
    expect((await getDoc(ref("alice"))).get("match.open")).toBe(false);
  });

  it("unlocks everything for the owner's user ID and nobody else", async () => {
    const meg = env.authenticatedContext(OWNER).firestore();
    const megStore = bridge.createStore(fs, meg, OWNER);
    await megStore.ensure();
    const p = await megStore.grant(["fighter-dino", "fighter-warrior", "frenzy", "iron-hammer"]);
    expect(p.owned).toContain("fighter-warrior");
    expect(p.fightPoints).toBe(100);

    await store("alice").ensure();
    await assertFails(store("alice").grant(["fighter-dino"]));
    // A different username gets nothing free.
    const other = env.authenticatedContext("carl", { email: "megaton2@players.bubba.game" }).firestore();
    await bridge.createStore(fs, other, "carl").ensure();
    await assertFails(bridge.createStore(fs, other, "carl").grant(["fighter-dino"]));
  });

  it("keeps the username megaton for the owner, even if that account is deleted", async () => {
    // The owner signed in as megaton saves normally.
    const owner = env.authenticatedContext(OWNER, { email: "megaton@players.bubba.game" }).firestore();
    await assertSucceeds(bridge.createStore(fs, owner, OWNER).ensure());
    // Someone else who signs up as megaton can't make or change a save at all.
    const faker = env.authenticatedContext("bob", { email: "megaton@players.bubba.game" }).firestore();
    await expect(bridge.createStore(fs, faker, "bob").ensure()).rejects.toThrow();
    await store("bob").ensure(); // a save made earlier as a guest
    await assertFails(bridge.createStore(fs, faker, "bob").settings({ displayName: "Megaton" }));
    await assertFails(bridge.createStore(fs, faker, "bob").grant(["fighter-dino"]));
  });

  it("saves trophies one at a time, and nothing else with them", async () => {
    await store("alice").ensure();
    let p = await store("alice").trophy("ladder-gorilla");
    expect(p.trophies).toEqual(["ladder-gorilla"]);
    p = await store("alice").trophy("tag-dino+gorilla");
    expect(p.trophies).toEqual(["ladder-gorilla", "tag-dino+gorilla"]);
    // Winning the same one again keeps one copy.
    p = await store("alice").trophy("ladder-gorilla");
    expect(p.trophies).toEqual(["ladder-gorilla", "tag-dino+gorilla"]);

    const two = ["ladder-gorilla", "tag-dino+gorilla"];
    await assertFails(updateDoc(ref("alice"), { trophies: [...two, "ladder-dino", "ladder-warrior"] }));
    await assertFails(updateDoc(ref("alice"), { trophies: [...two, "ladder-gorilla"] }));
    await assertFails(updateDoc(ref("alice"), { trophies: [...two, "gold-coins"] }));
    await assertFails(updateDoc(ref("alice"), { trophies: ["ladder-dino"] }));
    await assertFails(updateDoc(ref("alice"), { trophies: [...two, "ladder-dino"], fightPoints: 5000 }));
    await assertFails(updateDoc(ref("bob", "alice"), { trophies: ["ladder-dino"] }));
    await assertSucceeds(updateDoc(ref("alice"), { trophies: [...two, "ladder-dino"] }));
  });

  it("adds fighter card XP with a finished match, within the limits", async () => {
    await store("alice").ensure();
    await store("alice").start("m1");
    await backdateMatch("alice", 30);
    const r = await store("alice").finish("win", undefined, { gorilla: 50, hedgehog: 50 });
    expect(r.xpIds).toEqual(["gorilla", "hedgehog"]);
    expect((await store("alice").profile()).cards).toEqual([
      { id: "gorilla", xp: 50, stars: 0 },
      { id: "hedgehog", xp: 50, stars: 0 },
    ]);

    // Too much XP, three fighters, or XP on a too-short match: refused.
    const finish = (xp: Record<string, number>) => ({
      match: { id: "m2", startedAt: Timestamp.fromMillis(Date.now() - 30000), open: false },
      lastResult: "win", dailyDay: bridge.utcDay(Date.now()), dailyEarned: 100, fightPoints: 200, xp, lastXp: Object.keys(xp),
    });
    for (const xp of [{ gorilla: 500 }, { gorilla: 60, hedgehog: 60, dino: 10 }]) {
      await store("alice").start("m2");
      await backdateMatch("alice", 30);
      await assertFails(updateDoc(ref("alice"), finish(xp)));
    }
    await store("alice").start("m2");
    await assertFails(updateDoc(ref("alice"), finish({ gorilla: 10 }))); // only just started
    await store("alice").start("m3");
    const short = await store("alice").finish("win", undefined, { gorilla: 40 });
    expect(short.xpIds).toEqual([]);
    expect((await store("alice").profile()).cards[0].xp).toBe(50);
  });

  it("powers up a fighter card for its price once it is level 4", async () => {
    await store("alice").ensure();
    await assertFails(updateDoc(ref("alice"), { stars: { gorilla: 1 }, fightPoints: 0, lastPromote: "gorilla" })); // level 1
    await setCoins("alice", { xp: { gorilla: 180 }, fightPoints: 450 });
    let p = await store("alice").promote("gorilla", 200);
    expect(p.fightPoints).toBe(250);
    expect(p.cards).toEqual([{ id: "gorilla", xp: 180, stars: 1 }]);
    // Star 2 needs level 8; skipping stars, cheap prices and free XP are refused.
    await setCoins("alice", { fightPoints: 1000 });
    await assertFails(updateDoc(ref("alice"), { stars: { gorilla: 2 }, fightPoints: 600, lastPromote: "gorilla" })); // level 4, not 8
    await assertFails(updateDoc(ref("alice"), { stars: { gorilla: 3 }, fightPoints: 0, lastPromote: "gorilla" }));
    await assertFails(updateDoc(ref("alice"), { stars: { gorilla: 1, hedgehog: 1 }, fightPoints: 800, lastPromote: "hedgehog" }));
    await assertFails(updateDoc(ref("alice"), { xp: { gorilla: 9999 } }));
  });

  it("keeps the old server-only collections closed to the game", async () => {
    await store("alice").ensure();
    await assertFails(setDoc(doc(db("alice"), "players/alice/ledger/x"), { delta: 1000 }));
    await assertFails(setDoc(doc(db("alice"), "abilities/roar"), { cost: 0 }));
  });
});
