// Qadam: тек UI көмекші функциялары (тақырып режимі, мобильді мәзір, тест таймері, растау).
// Бизнес-логика (прогресс, тест бағасы, XP) клиентте есептелмейді — бәрі серверде.
(function () {
  'use strict';

  const root = document.body;
  if (localStorage.getItem('qadam-theme') === 'dark') root.classList.add('dark');

  document.querySelectorAll('#themeToggle').forEach((button) => {
    button.setAttribute('aria-pressed', String(root.classList.contains('dark')));
    button.addEventListener('click', () => {
      root.classList.toggle('dark');
      const dark = root.classList.contains('dark');
      localStorage.setItem('qadam-theme', dark ? 'dark' : 'light');
      button.setAttribute('aria-pressed', String(dark));
      document.dispatchEvent(new CustomEvent('qadam:theme', { detail: { dark } }));
    });
  });

  // Gamification хабарламалары: жабу батырмасы және 8 секундтан кейін автоматты жасыру (мәтін сервер рендерлеген).
  document.querySelectorAll('[data-toast]').forEach((toast) => {
    const hide = () => { toast.classList.add('hide'); setTimeout(() => toast.remove(), 350); };
    const close = toast.querySelector('[data-toast-close]');
    if (close) close.addEventListener('click', hide);
    setTimeout(hide, 8000);
  });

  const menuToggle = document.getElementById('menuToggle');
  if (menuToggle) {
    menuToggle.addEventListener('click', () => {
      const nav = document.querySelector('.main-nav');
      if (!nav) return;
      const open = nav.classList.toggle('open');
      menuToggle.setAttribute('aria-expanded', String(open));
    });
  }

  // Тест таймері: тек көрсету үшін. Уақыт шегі серверде тексеріледі.
  const timer = document.querySelector('[data-expires-at]');
  if (timer) {
    const expiresAt = Date.parse(timer.getAttribute('data-expires-at'));
    const tick = () => {
      const left = Math.max(0, Math.floor((expiresAt - Date.now()) / 1000));
      const minutes = String(Math.floor(left / 60)).padStart(2, '0');
      const seconds = String(left % 60).padStart(2, '0');
      timer.textContent = `${minutes}:${seconds}`;
      if (left === 0) {
        timer.classList.add('expired');
        clearInterval(handle);
      }
    };
    const handle = setInterval(tick, 1000);
    tick();
  }

  // Қайталанатын submit-тен қорғау (сервер жағында да қорғау бар).
  document.querySelectorAll('form[data-single-submit]').forEach((form) => {
    form.addEventListener('submit', () => {
      form.querySelectorAll('button[type="submit"]').forEach((b) => { b.disabled = true; });
    });
  });

  // Қауіпті әрекеттерді растау (архивтеу, бұғаттау).
  document.querySelectorAll('form[data-confirm]').forEach((form) => {
    form.addEventListener('submit', (event) => {
      if (!window.confirm(form.getAttribute('data-confirm'))) event.preventDefault();
    });
  });
})();
