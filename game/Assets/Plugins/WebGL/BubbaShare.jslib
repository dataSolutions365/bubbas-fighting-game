// The SHARE button on the home screen (see GorillaArenaShare.cs).
// Opens the phone's share sheet when the browser has one, or copies the game's address.
// The address is the page the game is playing on, unless the page sets window.BubbaShareUrl.
mergeInto(LibraryManager.library, {
  // Returns 1 when the share sheet opened, 2 when the address was copied, 0 when neither worked.
  BubbaShare_Share: function (titlePtr, textPtr) {
    var title = UTF8ToString(titlePtr);
    var text = UTF8ToString(textPtr);
    var url = window["BubbaShareUrl"] || (location.origin + location.pathname);

    function copyOld() {
      try {
        var box = document.createElement("textarea");
        box.value = url;
        box.setAttribute("readonly", "");
        box.style.position = "fixed";
        box.style.top = "-1000px";
        document.body.appendChild(box);
        box.select();
        box.setSelectionRange(0, url.length);
        var ok = document.execCommand("copy");
        document.body.removeChild(box);
        return ok;
      } catch (e) {
        return false;
      }
    }

    function copy() {
      if (navigator.clipboard && window.isSecureContext) {
        navigator.clipboard.writeText(url).catch(copyOld);
        return true;
      }
      return copyOld();
    }

    if (navigator.share) {
      try {
        navigator.share({ title: title, text: text, url: url }).catch(function (e) {
          // Closing the share sheet is fine; any other refusal falls back to copying.
          if (!e || e.name !== "AbortError") copy();
        });
        return 1;
      } catch (e) {
        // fall through to copying
      }
    }
    return copy() ? 2 : 0;
  },

  // The address the SHARE button sends, for the message when sharing didn't work.
  BubbaShare_Url: function () {
    var url = window["BubbaShareUrl"] || (location.origin + location.pathname);
    var size = lengthBytesUTF8(url) + 1;
    var buffer = _malloc(size);
    stringToUTF8(url, buffer, size);
    return buffer;
  }
});
