// Applies the saved theme before the first paint (no flash). A file, not inline: the CSP allows 'self' scripts only.
try {
  var t = localStorage.getItem("sw-theme");
  if (t === "light" || t === "dark") document.documentElement.dataset.theme = t;
} catch (e) { /* private mode */ }
