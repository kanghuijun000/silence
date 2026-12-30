mergeInto(LibraryManager.library, {
  SILENCE_RecordDiagnostic: function (messagePtr) {
    var message = UTF8ToString(messagePtr);
    if (typeof window === "undefined") return;
    if (!Array.isArray(window.__silenceDiagnostics)) {
      window.__silenceDiagnostics = [];
    }
    window.__silenceDiagnostics.push(message);
    if (window.__silenceDiagnostics.length > 2000) {
      window.__silenceDiagnostics.splice(0, window.__silenceDiagnostics.length - 2000);
    }
  }
});
