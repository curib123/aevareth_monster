mergeInto(LibraryManager.library, {
  UiAuditPublish: function(value) { window.__uiAudit = JSON.parse(UTF8ToString(value)); }
});
