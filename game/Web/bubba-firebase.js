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
    apiKey: "AIzaSyBpZXuordv3KUegWSNhz-LbG1g-yk1PyQ0",
    authDomain: "bubba-street-fight.firebaseapp.com",
    projectId: "bubba-street-fight",
    storageBucket: "bubba-street-fight.firebasestorage.app",
    messagingSenderId: "108145987019",
    appId: "1:108145987019:web:e51b3a7ed7dc0849ec7a4e",
  };

  var SDK = "https://www.gstatic.com/firebasejs/12.19.0/";

  // Must match firebase/firestore.rules.
  var ECONOMY = {
    startingCoins: 100,
    starterItems: ["roar", "pounce", "arena-smash", "punch-flurry", "speed-kick", "quake-slam", "whirlwind", "sky-cutter", "shuriken", "hurricane-kick"],
    starterLoadout: ["roar", "pounce"],
    matchCoins: { win: 100, draw: 50, loss: 25 },
    premiumMultiplier: 1.5,
    dailyCap: 1000,
    premiumDailyCap: 2000,
    // A little inside the rules' 20 seconds / 30 minutes, for clock differences.
    minMatchMs: 21000,
    maxMatchMs: 29 * 60 * 1000,
  };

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
    };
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
            selectedFighter: fighter || "gorilla",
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

      start: function (matchId) {
        return fs.updateDoc(ref, { match: { id: matchId, startedAt: fs.serverTimestamp(), open: true } })
          .then(function () { return { matchId: matchId }; });
      },

      /// Closes the open match and adds its coins. If the server won't accept
      /// the coins (clock trouble), the match is still closed with none.
      finish: function (result, nowMs) {
        function attempt(allowCoins) {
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
              if (elapsed < ECONOMY.minMatchMs) { award = 0; reason = "too-short"; }
              else if (elapsed > ECONOMY.maxMatchMs) { award = 0; reason = "abandoned"; }
              else if (earned + full > cap) { award = Math.max(0, cap - earned); reason = "daily-cap"; }
              if (!allowCoins && award > 0) { award = 0; reason = "not-saved"; }
              tx.update(ref, {
                match: { id: m.id, startedAt: m.startedAt, open: false },
                fightPoints: p.fightPoints + award,
                dailyDay: day,
                dailyEarned: earned + award,
                lastResult: result,
              });
              return { pointsAwarded: award, fightPoints: p.fightPoints + award, reason: reason };
            });
          });
        }
        return attempt(true).catch(function (err) {
          if (String(err && err.code).indexOf("permission-denied") < 0) throw err;
          return attempt(false);
        });
      },
    };
  }

  // ---------- Page side: load Firebase, sign in, answer the game ----------

  var store = null;
  var starting = null;
  var game = null; // the Unity instance, once the page has it
  var waiting = [];

  function load(name) {
    // Written this way so Unity's build tools never try to bundle it.
    return new Function("u", "return import(u)")(SDK + name);
  }

  function configured() {
    return !!(FIREBASE_CONFIG.apiKey && FIREBASE_CONFIG.projectId && FIREBASE_CONFIG.appId);
  }

  function connect(fighter) {
    if (!starting) {
      starting = Promise.all([load("firebase-app.js"), load("firebase-auth.js"), load("firebase-firestore.js")])
        .then(function (mods) {
          var app = mods[0].initializeApp(FIREBASE_CONFIG);
          var auth = mods[1].getAuth(app);
          var db = mods[2].getFirestore(app);
          return new Promise(function (resolve, reject) {
            var stop = mods[1].onAuthStateChanged(auth, function (user) {
              if (user) { stop(); resolve(user); }
            }, reject);
            if (!auth.currentUser) mods[1].signInAnonymously(auth).catch(reject);
          }).then(function (user) {
            store = createStore(mods[2], db, user.uid);
            return store;
          });
        });
      starting.catch(function () { starting = null; });
    }
    return starting.then(function (s) { return s.ensure(fighter); });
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
    else if (req.action === "profile") work = store.profile();
    else if (req.action === "settings") {
      // The game names the fields it means; the rest of args are blank defaults.
      var picked = {};
      (a.fields || []).forEach(function (k) { picked[k] = a[k]; });
      work = store.settings(picked);
    }
    else if (req.action === "buy") work = store.buy(a.itemId, a.price);
    else if (req.action === "start") work = store.start(a.matchId);
    else if (req.action === "finish") work = store.finish(a.result);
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
    ECONOMY: ECONOMY,
  };
  if (typeof module !== "undefined" && module.exports) module.exports = root.BubbaFirebase;
})(typeof window !== "undefined" ? window : globalThis);
