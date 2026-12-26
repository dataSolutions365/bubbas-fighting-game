// Saved coins, specials and weapons for the web build (Unity WebGL can't use
// the Firebase Unity SDK, so the game talks to this file instead).
//
// WebBuild.cs copies this file next to index.html and loads it with a
// <script> tag. The game sends JSON requests through
// Assets/Plugins/WebGL/BubbaFirebase.jslib and gets JSON replies back on the
// "WebFirebaseBridge" object.
//
// There are no Cloud Functions (free Spark plan). firebase/firestore.rules
// checks every write, so the numbers below only need to match the rules.
(function (root) {
  "use strict";

  // Paste the firebaseConfig from Firebase console > Project settings > Your apps.
  // These values are not secret: every web app ships them to the browser.
  var FIREBASE_CONFIG = {
    apiKey: "AIzaSyAEFRKnfQmJbUHopGIx1oCbAcADN9ueycM",
    authDomain: "bubba-street-fight-b7f9f.firebaseapp.com",
    projectId: "bubba-street-fight-b7f9f",
    storageBucket: "bubba-street-fight-b7f9f.firebasestorage.app",
    messagingSenderId: "13333084470",
    appId: "1:13333084470:web:8eea4bcf6adf3d9aa31b97",
  };

  var SDK = "https://www.gstatic.com/firebasejs/12.19.0/";

  // Firebase App Check: proves requests come from this game's web page, so a
  // script can't make thousands of guest accounts. Off while blank. To turn it
  // on, make a reCAPTCHA Enterprise key in Firebase console > App Check and
  // paste its site key here (docs/app-check.md has the steps).
  var APP_CHECK_SITE_KEY = "";

  // Must match firebase/firestore.rules.
  var ECONOMY = {
    startingCoins: 100,
    starterItems: ["roar", "pounce", "arena-smash", "punch-flurry", "speed-kick", "quake-slam", "whirlwind", "sky-cutter", "shuriken", "hurricane-kick"],
    starterLoadout: ["roar", "pounce"],
    matchCoins: { win: 100, draw: 50, loss: 25 },
    premiumMultiplier: 1.5,
    dailyCap: 1000,
    premiumDailyCap: 2000,
    // A little inside the rules' 20 seconds (40 for a win) / 30 minutes, for clock differences.
    minMatchMs: 21000,
    minWinMs: 41000,
    // Fighters everyone can play; the rest need "fighter-<id>" in owned.
    freeFighters: ["gorilla", "hedgehog"],
    maxMatchMs: 29 * 60 * 1000,
    // Fighter cards (FighterCards.cs): XP per fighter per fight, and star prices.
    maxXpPerFight: 60,
    promoteCost: [0, 200, 400, 700, 1000, 1500],
  };

  /// The XP a card needs before it can get this star: level 4, 8, 12, 16, 20
  /// (level L starts at 15 * L * (L - 1) XP).
  function promoteXp(star) {
    var level = star * 4;
    return 15 * level * (level - 1);
  }

  function utcDay(ms) {
    var d = new Date(ms);
    return d.getUTCFullYear() + "-" + (d.getUTCMonth() + 1) + "-" + d.getUTCDate();
  }

  function toProfile(data) {
    return {
      displayName: data.displayName || "Fighter",
      fightPoints: data.fightPoints || 0,
      isPremium: data.isPremium === true,
      selectedFighter: data.selectedFighter || "gorilla",
      equippedAbilities: data.equippedAbilities || [],
      equippedWeapons: data.equippedWeapons || [],
      owned: data.owned || [],
      trophies: data.trophies || [],
      cards: cardsOf(data),
    };
  }

  /// Fighter cards as a list (the game's JSON reader can't read maps).
  function cardsOf(data) {
    var xp = data.xp || {}, stars = data.stars || {};
    var ids = Object.keys(xp).concat(Object.keys(stars).filter(function (k) { return !(k in xp); }));
    return ids.map(function (id) { return { id: id, xp: xp[id] || 0, stars: stars[id] || 0 }; });
  }

  function friendly(err) {
    var code = err && err.code ? String(err.code) : "";
    if (code.indexOf("permission-denied") >= 0) return "The server said no to that.";
    if (code.indexOf("unavailable") >= 0) return "Can't reach the server. Check your connection.";
    if (code.indexOf("admin-restricted-operation") >= 0 || code.indexOf("operation-not-allowed") >= 0)
      return "Turn on Anonymous sign-in in the Firebase console.";
    return (err && err.message) || String(err);
  }

  /// The player's saved data. fs is the Firestore module, db a Firestore
  /// instance, uid the signed-in player. Kept apart from the page code so the
  /// tests can run it against the Firestore emulator.
  function createStore(fs, db, uid) {
    var ref = fs.doc(db, "players", uid);

    function read() {
      return fs.getDoc(ref).then(function (snap) { return snap.exists() ? snap.data() : null; });
    }

    return {
      /// Makes the profile on first launch, then returns it.
      ensure: function (fighter) {
        return read().then(function (data) {
          if (data) return toProfile(data);
          var fresh = {
            displayName: "Fighter",
            fightPoints: ECONOMY.startingCoins,
            isPremium: false,
            selectedFighter: ECONOMY.freeFighters.indexOf(fighter) >= 0 ? fighter : "gorilla",
            equippedAbilities: ECONOMY.starterLoadout.slice(),
            equippedWeapons: [],
            owned: ECONOMY.starterItems.slice(),
            dailyDay: "",
            dailyEarned: 0,
            createdAt: fs.serverTimestamp(),
          };
          return fs.setDoc(ref, fresh).then(read).then(toProfile);
        });
      },

      profile: function () {
        return read().then(function (data) {
          if (!data) throw new Error("Player profile missing.");
          return toProfile(data);
        });
      },

      /// Any of selectedFighter, equippedAbilities, equippedWeapons, displayName.
      settings: function (changes) {
        var allowed = {};
        ["selectedFighter", "equippedAbilities", "equippedWeapons", "displayName"].forEach(function (k) {
          if (changes[k] !== undefined && changes[k] !== null) allowed[k] = changes[k];
        });
        return fs.updateDoc(ref, allowed).then(this.profile);
      },

      /// Spends coins on one item. The rules check the price, so a wrong one just fails.
      buy: function (itemId, price) {
        return fs.runTransaction(db, function (tx) {
          return tx.get(ref).then(function (snap) {
            var p = snap.data();
            var owned = p.owned || [];
            if (owned.indexOf(itemId) >= 0) throw new Error("You already own that.");
            if (p.fightPoints < price) throw new Error("Not enough coins.");
            var after = owned.concat([itemId]);
            tx.update(ref, { fightPoints: p.fightPoints - price, owned: after, lastBuy: itemId });
            p.fightPoints -= price;
            p.owned = after;
            return toProfile(p);
          });
        });
      },

      /// Adds items for free. The rules only allow this for the owner's account.
      grant: function (ids) {
        return read().then(function (p) {
          var owned = (p.owned || []).slice();
          ids.forEach(function (id) { if (owned.indexOf(id) < 0) owned.push(id); });
          return fs.updateDoc(ref, { owned: owned });
        }).then(this.profile);
      },

      /// Adds a trophy the player won. Already have it: nothing changes.
      trophy: function (trophyId) {
        return fs.runTransaction(db, function (tx) {
          return tx.get(ref).then(function (snap) {
            var p = snap.data();
            var trophies = p.trophies || [];
            if (trophies.indexOf(trophyId) < 0) {
              trophies = trophies.concat([trophyId]);
              tx.update(ref, { trophies: trophies });
            }
            p.trophies = trophies;
            return toProfile(p);
          });
        });
      },

      /// Fighter cards: spends points on this fighter's next power-up star.
      promote: function (fighterId, price) {
        return fs.runTransaction(db, function (tx) {
          return tx.get(ref).then(function (snap) {
            var p = snap.data();
            var stars = Object.assign({}, p.stars || {});
            var star = (stars[fighterId] || 0) + 1;
            if (star >= ECONOMY.promoteCost.length) throw new Error("That fighter is fully powered up.");
            if (((p.xp || {})[fighterId] || 0) < promoteXp(star)) throw new Error("Reach level " + star * 4 + " first.");
            var cost = ECONOMY.promoteCost[star];
            if (price !== undefined && price !== cost) throw new Error("The price changed. Try again.");
            if (p.fightPoints < cost) throw new Error("Not enough coins.");
            stars[fighterId] = star;
            tx.update(ref, { fightPoints: p.fightPoints - cost, stars: stars, lastPromote: fighterId });
            p.fightPoints -= cost;
            p.stars = stars;
            return toProfile(p);
          });
        });
      },

      /// Opens a match. The rules check that fighter is unlocked.
      start: function (matchId, fighter, opponent) {
        var match = { id: matchId, startedAt: fs.serverTimestamp(), open: true,
                      fighter: fighter || "gorilla", opponent: opponent || "cpu" };
        return fs.updateDoc(ref, { match: match })
          .then(function () { return { matchId: matchId }; });
      },

      /// Closes the open match and adds its coins, and XP to the fighter cards
      /// in xp ({ fighterId: amount }, at most 2). If the server won't accept
      /// the coins (clock trouble), the match is still closed with none.
      finish: function (result, nowMs, xp) {
        function attempt(allowCoins, allowXp) {
          return fs.runTransaction(db, function (tx) {
            return tx.get(ref).then(function (snap) {
              var p = snap.data();
              var m = p.match;
              if (!m || m.open !== true) throw new Error("That match is already finished.");
              var now = nowMs !== undefined ? nowMs : Date.now();
              var day = utcDay(now);
              var earned = p.dailyDay === day ? (p.dailyEarned || 0) : 0;
              var premium = p.isPremium === true;
              var cap = premium ? ECONOMY.premiumDailyCap : ECONOMY.dailyCap;
              var elapsed = now - m.startedAt.toMillis();
              var base = ECONOMY.matchCoins[result] || 0;
              var full = premium ? Math.floor(base * ECONOMY.premiumMultiplier) : base;
              var reason = "ok", award = full;
              var minMs = result === "win" ? ECONOMY.minWinMs : ECONOMY.minMatchMs;
              if (elapsed < minMs) { award = 0; reason = "too-short"; }
              else if (elapsed > ECONOMY.maxMatchMs) { award = 0; reason = "abandoned"; }
              else if (earned + full > cap) { award = Math.max(0, cap - earned); reason = "daily-cap"; }
              if (!allowCoins && award > 0) { award = 0; reason = "not-saved"; }
              var change = {
                match: Object.assign({}, m, { open: false }),
                fightPoints: p.fightPoints + award,
                dailyDay: day,
                dailyEarned: earned + award,
                lastResult: result,
              };
              // XP only for a real fight (the rules check the same 20 seconds).
              var ids = [], gained = [], total = [];
              if (allowCoins && allowXp && elapsed >= ECONOMY.minMatchMs && reason !== "abandoned") {
                var cards = Object.assign({}, p.xp || {});
                Object.keys(xp || {}).slice(0, 2).forEach(function (id) {
                  var add = Math.max(0, Math.min(ECONOMY.maxXpPerFight, Math.floor(xp[id]) || 0));
                  if (add <= 0) return;
                  cards[id] = (cards[id] || 0) + add;
                  ids.push(id); gained.push(add); total.push(cards[id]);
                });
                if (ids.length) { change.xp = cards; change.lastXp = ids; }
              }
              tx.update(ref, change);
              return { pointsAwarded: award, fightPoints: p.fightPoints + award, reason: reason,
                       xpIds: ids, xpGained: gained, xpTotal: total };
            });
          });
        }
        function denied(err) { return String(err && err.code).indexOf("permission-denied") >= 0; }
        // Coins and XP; if the server refuses, coins without XP; then the match closed with neither.
        return attempt(true, true).catch(function (err) {
          if (!denied(err)) throw err;
          return attempt(true, false);
        }).catch(function (err) {
          if (!denied(err)) throw err;
          return attempt(false, false);
        });
      },
    };
  }

  // ---------- Page side: load Firebase, sign in, answer the game ----------

  var store = null;
  var starting = null;
  var game = null; // the Unity instance, once the page has it
  var waiting = [];
  var fb = null; // { authMod, auth, fsMod, db } once Firebase has loaded

  // Players sign in with a username and password. Behind the scenes Firebase
  // keeps them as a made-up email address (nobody ever sees or gets mail at
  // it), so Firebase stores the password safely hashed instead of in the database.
  var USERNAME_DOMAIN = "@players.bubba.game";
  // Kept for the owner (firestore.rules reservedEmails() refuses saves from anyone else using them).
  var RESERVED_USERNAMES = ["megaton"];

  // The game listens for keys on the whole page and cancels them, so on phones
  // typed letters never reached the username box. This runs before the game
  // starts, so it sees key presses first: ones meant for the box don't reach the game.
  if (typeof window !== "undefined" && window.addEventListener) {
    ["keydown", "keyup", "keypress"].forEach(function (t) {
      window.addEventListener(t, function (e) {
        var box = document.getElementById("bubba-account");
        if (box && e.target && box.contains(e.target)) e.stopImmediatePropagation();
      }, true);
    });
  }

  function load(name) {
    // Written this way so Unity's build tools never try to bundle it.
    return new Function("u", "return import(u)")(SDK + name);
  }

  function configured() {
    return !!(FIREBASE_CONFIG.apiKey && FIREBASE_CONFIG.projectId && FIREBASE_CONFIG.appId);
  }

  /// The username of the signed-in account, or "" for a guest.
  function accountName() {
    var u = fb && fb.auth.currentUser;
    if (!u || u.isAnonymous || !u.email) return "";
    return u.email.slice(0, u.email.length - USERNAME_DOMAIN.length);
  }

  function withAccount(profile) {
    profile.account = accountName();
    profile.uid = (fb && fb.auth.currentUser && fb.auth.currentUser.uid) || "";
    return profile;
  }

  function useUser(user, fighter) {
    store = createStore(fb.fsMod, fb.db, user.uid);
    return store.ensure(fighter).then(withAccount);
  }

  function connect(fighter) {
    if (!starting) {
      var appCheck = APP_CHECK_SITE_KEY ? load("firebase-app-check.js") : Promise.resolve(null);
      starting = Promise.all([load("firebase-app.js"), load("firebase-auth.js"), load("firebase-firestore.js"), appCheck])
        .then(function (mods) {
          var app = mods[0].initializeApp(FIREBASE_CONFIG);
          // Must start before sign-in and Firestore send anything.
          if (mods[3]) {
            mods[3].initializeAppCheck(app, {
              provider: new mods[3].ReCaptchaEnterpriseProvider(APP_CHECK_SITE_KEY),
              isTokenAutoRefreshEnabled: true,
            });
          }
          fb = { authMod: mods[1], auth: mods[1].getAuth(app), fsMod: mods[2], db: mods[2].getFirestore(app) };
          return new Promise(function (resolve, reject) {
            var stop = mods[1].onAuthStateChanged(fb.auth, function (user) {
              if (user) { stop(); resolve(user); }
            }, reject);
            // Stay signed in on this device until the player signs out.
            mods[1].setPersistence(fb.auth, mods[1].browserLocalPersistence).catch(function () {}).then(function () {
              if (!fb.auth.currentUser) mods[1].signInAnonymously(fb.auth).catch(reject);
            });
          });
        });
      starting.catch(function () { starting = null; });
    }
    return starting.then(function (user) { return useUser(fb.auth.currentUser || user, fighter); });
  }

  function signOut() {
    var A = fb.authMod;
    return A.signOut(fb.auth)
      .then(function () { return A.signInAnonymously(fb.auth); })
      .then(function (cred) { return useUser(cred.user); });
  }

  // ---------- The sign-in box (plain HTML, so phones get their own keyboard) ----------

  function authError(err) {
    var code = String(err && err.code);
    if (code.indexOf("email-already-in-use") >= 0 || code.indexOf("credential-already-in-use") >= 0) return "That username is taken. Try another.";
    if (code.indexOf("invalid-credential") >= 0 || code.indexOf("wrong-password") >= 0 || code.indexOf("user-not-found") >= 0 || code.indexOf("invalid-login") >= 0)
      return "Wrong username or password.";
    if (code.indexOf("weak-password") >= 0) return "The password needs at least 6 letters or numbers.";
    if (code.indexOf("too-many-requests") >= 0) return "Too many tries. Wait a minute and try again.";
    if (code.indexOf("operation-not-allowed") >= 0) return "Turn on Email/Password sign-in in the Firebase console.";
    if (code.indexOf("network") >= 0) return "Can't reach the server. Check your connection.";
    return friendly(err);
  }

  function el(tag, css, text) {
    var e = document.createElement(tag);
    if (css) e.style.cssText = css;
    if (text) e.textContent = text;
    return e;
  }

  /// Shows the box. Resolves with the profile once signed in, or the current
  /// profile if the player closes it.
  function accountBox() {
    return new Promise(function (resolve) {
      var A = fb.authMod;
      var shade = el("div", "position:fixed;inset:0;z-index:9999;background:rgba(0,0,0,.7);display:flex;align-items:center;justify-content:center;font-family:Arial,sans-serif");
      var box = el("div", "background:#1c1c22;color:#fff;border:3px solid #f5c518;border-radius:12px;padding:20px;width:300px;max-width:88vw;text-align:center");
      box.appendChild(el("div", "font-size:22px;font-weight:bold;color:#f5c518;margin-bottom:4px", "SAVE YOUR FIGHTER"));
      box.appendChild(el("div", "font-size:14px;margin-bottom:12px;color:#ccc", "Pick a username and password to keep your coins and fighters on any device."));
      var input = "display:block;width:100%;box-sizing:border-box;margin:6px 0;padding:10px;font-size:18px;border-radius:6px;border:1px solid #666;background:#fff;color:#000";
      var name = el("input", input); name.placeholder = "Username"; name.autocomplete = "username"; name.autocapitalize = "none"; name.spellcheck = false;
      var pass = el("input", input); pass.type = "password"; pass.placeholder = "Password (6 or more)"; pass.autocomplete = "current-password";
      var msg = el("div", "min-height:20px;font-size:14px;color:#ff8a80;margin:6px 0");
      var button = "display:block;width:100%;margin:6px 0;padding:11px;font-size:17px;font-weight:bold;border:none;border-radius:6px;cursor:pointer";
      var create = el("button", button + ";background:#d63b2a;color:#fff", "CREATE ACCOUNT");
      var login = el("button", button + ";background:#f5c518;color:#000", "SIGN IN");
      var close = el("button", button + ";background:#444;color:#fff", "Not now");
      [name, pass, msg, create, login, close].forEach(function (e) { box.appendChild(e); });
      shade.id = "bubba-account";
      shade.appendChild(box);
      document.body.appendChild(shade);
      setTimeout(function () { name.focus(); }, 50);

      var busy = false;
      function done(result) {
        document.body.removeChild(shade);
        resolve(result);
      }
      function check() {
        var u = name.value.trim();
        if (!/^[A-Za-z0-9_]{3,16}$/.test(u)) { msg.textContent = "Username: 3 to 16 letters, numbers or _"; return null; }
        if (pass.value.length < 6) { msg.textContent = "The password needs at least 6 letters or numbers."; return null; }
        return { user: u, email: u.toLowerCase() + USERNAME_DOMAIN, password: pass.value };
      }
      function run(work) {
        if (busy) return;
        var c = check();
        if (!c) return;
        busy = true;
        msg.style.color = "#ccc";
        msg.textContent = "One moment...";
        work(c).then(done, function (err) {
          busy = false;
          msg.style.color = "#ff8a80";
          msg.textContent = authError(err);
        });
      }
      create.onclick = function () {
        run(function (c) {
          if (RESERVED_USERNAMES.indexOf(c.user.toLowerCase()) >= 0) {
            var taken = new Error("taken"); taken.code = "auth/email-already-in-use";
            return Promise.reject(taken);
          }
          var me = fb.auth.currentUser;
          var cred = A.EmailAuthProvider.credential(c.email, c.password);
          // A guest keeps everything they've earned: the account is added to the same player.
          var made = me && me.isAnonymous ? A.linkWithCredential(me, cred) : A.createUserWithEmailAndPassword(fb.auth, c.email, c.password);
          return made.then(function (r) {
            return useUser(r.user).then(function () { return store.settings({ displayName: c.user }); }).then(withAccount);
          });
        });
      };
      login.onclick = function () {
        run(function (c) {
          return A.signInWithEmailAndPassword(fb.auth, c.email, c.password).then(function (r) { return useUser(r.user); });
        });
      };
      pass.addEventListener("keydown", function (e) { if (e.key === "Enter") login.onclick(); });
      close.onclick = function () {
        if (!busy) store.profile().then(withAccount).then(done, function () { done(null); });
      };
    });
  }

  function reply(message) {
    if (game) game.SendMessage("WebFirebaseBridge", "OnReply", message);
    else waiting.push(message);
  }

  function handle(json) {
    var req;
    try { req = JSON.parse(json); } catch (e) { return; }
    var a = req.args || {};
    var work;
    if (!configured()) work = Promise.reject(new Error("not-configured"));
    else if (req.action === "init") work = connect(a.fighter);
    else if (!store) work = Promise.reject(new Error("Not signed in yet."));
    else if (req.action === "profile") work = store.profile().then(withAccount);
    else if (req.action === "settings") {
      // The game names the fields it means; the rest of args are blank defaults.
      var picked = {};
      (a.fields || []).forEach(function (k) { picked[k] = a[k]; });
      work = store.settings(picked).then(withAccount);
    }
    else if (req.action === "buy") work = store.buy(a.itemId, a.price).then(withAccount);
    else if (req.action === "trophy") work = store.trophy(a.itemId).then(withAccount);
    else if (req.action === "start") work = store.start(a.matchId, a.fighter, a.opponent);
    else if (req.action === "finish") {
      var xp = {};
      (a.fields || []).forEach(function (id, i) { xp[id] = (a.amounts || [])[i] || 0; });
      work = store.finish(a.result, undefined, xp);
    }
    else if (req.action === "promote") work = store.promote(a.itemId, a.price).then(withAccount);
    else if (req.action === "account") work = accountBox();
    else if (req.action === "signout") work = signOut();
    else if (req.action === "grant") work = store.grant(a.fields || []).then(withAccount);
    else work = Promise.reject(new Error("Unknown request " + req.action));
    work.then(function (data) {
      reply(JSON.stringify({ id: req.id, ok: true, data: JSON.stringify(data) }));
    }, function (err) {
      if (err && err.message !== "not-configured") console.warn("Bubba save:", err);
      reply(JSON.stringify({ id: req.id, ok: false, error: err && err.message === "not-configured" ? "not-configured" : friendly(err) }));
    });
  }

  root.BubbaFirebase = {
    handle: handle,
    configured: configured,
    /// index.html calls this once createUnityInstance resolves.
    attach: function (unityInstance) {
      game = unityInstance;
      var queued = waiting;
      waiting = [];
      queued.forEach(reply);
    },
    createStore: createStore,
    utcDay: utcDay,
    promoteXp: promoteXp,
    ECONOMY: ECONOMY,
  };
  if (typeof module !== "undefined" && module.exports) module.exports = root.BubbaFirebase;
})(typeof window !== "undefined" ? window : globalThis);
