// Loaded in <head>, before the page is drawn: applies the saved language and theme
// so the page does not flash in the wrong language or colours.
(() => {
  const root = document.documentElement;
  let lang = null, theme = null;
  try { lang = localStorage.getItem('pwnlabs-docs-lang'); theme = localStorage.getItem('pwnlabs-docs-theme'); } catch { /* blocked */ }
  root.dataset.lang = lang || ((navigator.language || 'en').toLowerCase().startsWith('ro') ? 'ro' : 'en');
  root.lang = root.dataset.lang;
  if (theme === 'light' || theme === 'dark') root.dataset.theme = theme;
})();
