// Action-movie intro that plays over the page while the Unity game loads.
//
// Load it with <script src="intro/bubba-intro.js"></script> placed before the
// Unity loader script, with intro/bubba_intro_web.mp4 and intro/poster.jpg next
// to it. Browsers block video sound until the player touches the page, so the
// intro starts on a "TAP TO PLAY" screen. SKIP (or Esc/Enter/Space) ends it at
// any time. It shows once per browser tab session.
(function () {
  "use strict";
  var KEY = "bubbaIntroSeen";
  try { if (sessionStorage.getItem(KEY)) return; } catch (e) {}
  var base = (document.currentScript && document.currentScript.src || "").replace(/[^\/]*$/, "");
  // The page's version tag (?v=...) goes on the video too, so a new intro is not stuck in browser caches.
  var version = ((document.currentScript && document.currentScript.src || "").match(/\?.*$/) || [""])[0];

  var css =
    "#bubba-intro{position:fixed;inset:0;z-index:2147483000;background:#000;display:flex;align-items:center;justify-content:center;transition:opacity .6s}" +
    "#bubba-intro video{width:100%;height:100%;object-fit:contain;background:#000}" +
    "#bubba-intro .bi-play{position:absolute;inset:0;display:flex;flex-direction:column;align-items:center;justify-content:center;gap:18px;background:rgba(0,0,0,.45);cursor:pointer;font-family:Impact,'Arial Black',sans-serif;color:#fff;text-align:center}" +
    "#bubba-intro .bi-title{font:bold clamp(30px,6.5vmax,72px)/1.02 Arial,Helvetica,sans-serif;color:#ffcc5c;letter-spacing:1px;-webkit-text-stroke:2px #000;paint-order:stroke fill;text-shadow:3px 3px 0 #000,-3px 3px 0 #000,3px -3px 0 #000,-3px -3px 0 #000,0 6px 22px #000}" +
    "#bubba-intro .bi-title span{display:block}" +
    "#bubba-intro .bi-title .bi-of{font-size:.42em;margin:.15em 0}" +
    "#bubba-intro .bi-btn{font-size:clamp(18px,3.4vmax,30px);padding:.5em 1.4em;border:3px solid #ffcc5c;border-radius:8px;background:rgba(0,0,0,.6);animation:bi-pulse 1.2s infinite}" +
    "#bubba-intro .bi-skip{position:absolute;right:max(16px,env(safe-area-inset-right));bottom:max(16px,env(safe-area-inset-bottom));font:bold 16px Arial,sans-serif;color:#fff;background:rgba(0,0,0,.55);border:2px solid rgba(255,255,255,.7);border-radius:6px;padding:8px 16px;cursor:pointer}" +
    // Phones held sideways are wider than the film: fill the screen (the thin black bars fall off the edges).
    "@media (orientation:landscape) and (max-height:540px){#bubba-intro video{object-fit:cover}}" +
    "@keyframes bi-pulse{50%{transform:scale(1.06)}}";

  function start() {
    var style = document.createElement("style");
    style.textContent = css;
    document.head.appendChild(style);

    var box = document.createElement("div");
    box.id = "bubba-intro";
    var video = document.createElement("video");
    video.src = base + "bubba_intro_web.mp4" + version;
    video.poster = base + "poster.jpg" + version;
    video.preload = "auto";
    video.playsInline = true;
    video.setAttribute("playsinline", "");
    var play = document.createElement("div");
    play.className = "bi-play";
    play.innerHTML = '<div class="bi-title"><span>CHAMPIONS</span><span class="bi-of">~ OF THE ~</span><span>REALM</span></div><div class="bi-btn">&#9654; TAP TO PLAY</div>';
    var skip = document.createElement("button");
    skip.className = "bi-skip";
    skip.type = "button";
    skip.textContent = "SKIP >>";
    box.appendChild(video);
    box.appendChild(play);
    box.appendChild(skip);
    document.body.appendChild(box);

    // A phone held upright (or with its rotation locked) gets the intro turned sideways, like
    // the game, so turning the phone shows it full size.
    var phone = /iPhone|iPad|iPod|Android/i.test(navigator.userAgent) || (/Macintosh/.test(navigator.userAgent) && navigator.maxTouchPoints > 1);
    function fit() {
      var w = window.innerWidth, h = window.innerHeight, turned = h > w, s = box.style;
      s.inset = turned ? "auto" : "";
      s.left = s.top = turned ? "0" : "";
      s.width = turned ? h + "px" : "";
      s.height = turned ? w + "px" : "";
      s.transformOrigin = "0 0";
      s.transform = turned ? "translateX(" + w + "px) rotate(90deg)" : "";
    }
    var fitTimer = 0;
    if (phone) {
      fit();
      window.addEventListener("resize", fit);
      fitTimer = setInterval(fit, 400);
    }

    var done = false;
    function finish() {
      if (done) return;
      done = true;
      clearInterval(fitTimer);
      window.removeEventListener("resize", fit);
      try { sessionStorage.setItem(KEY, "1"); } catch (e) {}
      try { video.pause(); } catch (e) {}
      document.removeEventListener("keydown", onKey, true);
      box.style.opacity = "0";
      box.style.pointerEvents = "none";
      setTimeout(function () { if (box.parentNode) box.parentNode.removeChild(box); }, 650);
    }
    function onKey(e) {
      // Keep key presses away from the game while the intro is up.
      e.stopPropagation();
      if (e.key === "Escape" || e.key === "Enter" || e.key === " ") { e.preventDefault(); finish(); }
    }
    function stop(e) { e.stopPropagation(); }

    play.addEventListener("click", function (e) {
      e.stopPropagation();
      play.style.display = "none";
      var p = video.play();
      if (p && p.catch) p.catch(function () {
        // Sound blocked: play muted rather than not at all.
        video.muted = true;
        video.play().catch(finish);
      });
    });
    skip.addEventListener("click", function (e) { e.stopPropagation(); finish(); });
    video.addEventListener("ended", finish);
    video.addEventListener("error", finish);
    ["pointerdown", "pointerup", "touchstart", "touchend", "mousedown", "mouseup", "wheel"].forEach(function (t) {
      box.addEventListener(t, stop);
    });
    document.addEventListener("keydown", onKey, true);
  }

  if (document.body) start();
  else document.addEventListener("DOMContentLoaded", start);
})();
