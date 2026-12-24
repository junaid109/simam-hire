// Built by Junaid Malik · Simam Digital
// Small progressive enhancements. Every page works without this file.
(function () {
  'use strict';

  // Meters: widths come from data attributes because the CSP forbids inline styles.
  document.querySelectorAll('[data-meter]').forEach(function (el) {
    var value = Math.max(0, Math.min(100, parseFloat(el.getAttribute('data-meter')) || 0));
    el.style.width = value + '%';
  });

  // Auto-submit filter forms when a select changes (depot switcher, status filters).
  document.querySelectorAll('select[data-autosubmit]').forEach(function (el) {
    el.addEventListener('change', function () { el.form.requestSubmit ? el.form.requestSubmit() : el.form.submit(); });
  });

  // Depot switcher in the back office stores the choice in a cookie, then reloads.
  var depot = document.getElementById('office-depot');
  if (depot) {
    depot.addEventListener('change', function () {
      document.cookie = 'hire-office-depot=' + encodeURIComponent(depot.value) + '; path=/; max-age=31536000; samesite=lax';
      window.location.reload();
    });
  }

  // Ask before irreversible actions.
  document.querySelectorAll('form[data-confirm], button[data-confirm]').forEach(function (el) {
    el.addEventListener(el.tagName === 'FORM' ? 'submit' : 'click', function (e) {
      if (!window.confirm(el.getAttribute('data-confirm'))) { e.preventDefault(); }
    });
  });
})();
