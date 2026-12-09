// Hands the game's save requests to bubba-firebase.js on the page
// (see game/Web/bubba-firebase.js). Replies come back on WebFirebaseBridge.OnReply.
mergeInto(LibraryManager.library, {
  BubbaFirebase_Send: function (jsonPtr) {
    var json = UTF8ToString(jsonPtr);
    var bridge = window["BubbaFirebase"];
    if (bridge && bridge["handle"]) {
      bridge["handle"](json);
      return;
    }
    // The page didn't load bubba-firebase.js: answer "not set up" so the game saves on the device.
    var id = 0;
    try { id = JSON.parse(json)["id"]; } catch (e) {}
    var reply = JSON.stringify({ id: id, ok: false, error: "not-configured", data: "" });
    var send = typeof SendMessage === "function" ? SendMessage : Module["SendMessage"];
    setTimeout(function () { send("WebFirebaseBridge", "OnReply", reply); }, 0);
  }
});
