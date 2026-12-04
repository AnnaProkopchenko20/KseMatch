(() => {
  'use strict';
  const key = 'ksematch.theme';
  const root = document.documentElement;
  if (!root) return;

  try {
    if (localStorage.getItem(key) === 'dark') root.dataset.theme = 'dark';
  } catch { /* Theme switching still works without storage. */ }

  document.addEventListener('DOMContentLoaded', () => {
    const button = document.querySelector('[data-theme-toggle]');
    if (!button) return;

    function syncToggle() {
      button.setAttribute('aria-pressed', String(root.dataset.theme === 'dark'));
      button.title = root.dataset.theme === 'dark' ? 'Switch to light theme' : 'Switch to dark theme';
    }

    button.addEventListener('click', () => {
      const dark = root.dataset.theme !== 'dark';
      if (dark) root.dataset.theme = 'dark';
      else delete root.dataset.theme;
      syncToggle();
      try {
        if (dark) localStorage.setItem(key, 'dark');
        else localStorage.removeItem(key);
      } catch { /* Theme switching still works without storage. */ }
    });
    syncToggle();
    button.hidden = false;
  });
})();
