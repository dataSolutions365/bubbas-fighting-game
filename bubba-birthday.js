// Bubba's birthday name. On Wednesday 23 December 2026 (Chicago time) the page calls the
// game "Bubba's Champions of the Realm": in the browser tab, under the game, on the
// TAP TO PLAY screen (with a Happy Birthday line). Every other day it changes nothing,
// so the normal name comes back on its own after the birthday.
//
// The game's own title and home screens make the same check in GorillaArenaHome.cs.
//
// Preview: add ?birthday=1 to the address to see it on any day, ?birthday=0 to hide it.
//
// WebBuild.cs copies this file next to index.html and loads it in <head>, after
// intro/bubba-intro.js.
(function (root) {
  "use strict";

  var YEAR = 2026, MONTH = 12, DAY = 23; // the birthday
  var CHICAGO_HOURS = -6;               // Chicago is UTC-6 all of December (no daylight saving)
  var NAME = "Bubba's Champions of the Realm";

  /** True on the birthday, Chicago time. `now` is a Date (default: right now). */
  function isBirthday(now) {
    var m = /[?&]birthday=([01])/.exec((root.location && root.location.search) || "");
    if (m) return m[1] === "1";
    var t = new Date((now || new Date()).getTime() + CHICAGO_HOURS * 3600 * 1000);
    return t.getUTCFullYear() === YEAR && t.getUTCMonth() + 1 === MONTH && t.getUTCDate() === DAY;
  }

  root.BubbaBirthday = { isBirthday: isBirthday, name: NAME };
  if (!root.document || !isBirthday()) return;
  var doc = root.document;

  doc.title = NAME;
  var appTitle = doc.querySelector('meta[name="apple-mobile-web-app-title"]');
  if (appTitle) appTitle.setAttribute("content", "Bubba's Champions");

  function decorate() {
    var footer = doc.querySelector("#unity-build-title");
    if (footer) footer.textContent = NAME;

    // The TAP TO PLAY screen (intro/bubba-intro.js): BUBBA'S above CHAMPIONS, and a
    // Happy Birthday line under REALM.
    var title = doc.querySelector("#bubba-intro .bi-title");
    if (!title || title.querySelector(".bi-bubba")) return;
    var style = doc.createElement("style");
    style.textContent =
      "#bubba-intro .bi-title .bi-bubba{font-size:.62em;margin-bottom:.08em}" +
      "#bubba-intro .bi-title .bi-hbd{font-size:.36em;margin-top:.35em;color:#fff}";
    doc.head.appendChild(style);
    var bubba = doc.createElement("span");
    bubba.className = "bi-bubba";
    bubba.textContent = "BUBBA'S";
    title.insertBefore(bubba, title.firstChild);
    var hbd = doc.createElement("span");
    hbd.className = "bi-hbd";
    hbd.textContent = "HAPPY BIRTHDAY, BUBBA!";
    title.appendChild(hbd);
  }

  // bubba-intro.js builds its screen on DOMContentLoaded too; this listener is added
  // after it, so it runs after it.
  if (doc.readyState === "loading") doc.addEventListener("DOMContentLoaded", decorate);
  else decorate();
})(typeof window !== "undefined" ? window : this);
