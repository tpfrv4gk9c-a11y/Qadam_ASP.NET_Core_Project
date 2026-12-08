// Qadam: тек интерфейс көмекшілері (тақырып, навигация, dropdown, растау терезесі, таймер, көшіру).
// Бизнес-логика (прогресс, тест бағасы, XP) клиентте есептелмейді — бәрі серверде.
(function () {
  'use strict';
  var root = document.documentElement;
  var store = {
    get: function (k) { try { return localStorage.getItem(k); } catch (e) { return null; } },
    set: function (k, v) { try { localStorage.setItem(k, v); } catch (e) { /* ignore */ } }
  };

  // ---------- Тақырып (Light / Dark) ----------
  function applyTheme(theme, persist) {
    root.classList.add('theme-switching');
    root.setAttribute('data-theme', theme);
    if (persist) store.set('qadam-theme', theme);
    document.querySelectorAll('[data-theme-toggle]').forEach(function (b) {
      var dark = theme === 'dark';
      b.setAttribute('aria-pressed', String(dark));
      b.setAttribute('aria-label', dark ? 'Ашық режимге ауысу' : 'Қараңғы режимге ауысу');
      b.setAttribute('title', dark ? 'Ашық режим' : 'Қараңғы режим');
    });
    document.dispatchEvent(new CustomEvent('qadam:theme', { detail: { dark: theme === 'dark' } }));
    window.setTimeout(function () { root.classList.remove('theme-switching'); }, 60);
  }
  applyTheme(root.getAttribute('data-theme') === 'dark' ? 'dark' : 'light', false);
  document.querySelectorAll('[data-theme-toggle]').forEach(function (b) {
    b.addEventListener('click', function () { applyTheme(root.getAttribute('data-theme') === 'dark' ? 'light' : 'dark', true); });
  });
  window.addEventListener('storage', function (e) {
    if (e.key === 'qadam-theme' && (e.newValue === 'dark' || e.newValue === 'light')) applyTheme(e.newValue, false);
  });

  // ---------- Жария мобильді мәзір ----------
  var menuToggle = document.getElementById('menuToggle');
  if (menuToggle) {
    menuToggle.addEventListener('click', function () {
      var header = menuToggle.closest('.site-header');
      if (!header) return;
      var open = header.classList.toggle('open');
      menuToggle.setAttribute('aria-expanded', String(open));
      menuToggle.setAttribute('aria-label', open ? 'Мәзірді жабу' : 'Мәзірді ашу');
    });
  }

  // ---------- Dashboard: sidebar drawer (mobile) және collapse (desktop) ----------
  var sidebar = document.getElementById('sidebar');
  var openBtn = document.querySelector('[data-sidebar-open]');
  function setDrawer(open) {
    root.classList.toggle('drawer-open', open);
    document.body.classList.toggle('no-scroll', open);
    if (openBtn) openBtn.setAttribute('aria-expanded', String(open));
    if (open && sidebar) {
      var first = sidebar.querySelector('a, button');
      if (first) first.focus();
    } else if (!open && openBtn && sidebar && sidebar.contains(document.activeElement)) {
      openBtn.focus();
    }
  }
  if (openBtn) openBtn.addEventListener('click', function () { setDrawer(!root.classList.contains('drawer-open')); });
  document.querySelectorAll('[data-sidebar-close]').forEach(function (el) { el.addEventListener('click', function () { setDrawer(false); }); });
  if (sidebar) {
    sidebar.addEventListener('keydown', function (e) {
      if (!root.classList.contains('drawer-open') || e.key !== 'Tab') return;
      var items = sidebar.querySelectorAll('a[href], button:not([disabled])');
      var visible = Array.prototype.filter.call(items, function (x) { return x.offsetParent !== null; });
      if (visible.length === 0) return;
      var first = visible[0], last = visible[visible.length - 1];
      if (e.shiftKey && document.activeElement === first) { e.preventDefault(); last.focus(); }
      else if (!e.shiftKey && document.activeElement === last) { e.preventDefault(); first.focus(); }
    });
  }
  window.matchMedia('(min-width: 1025px)').addEventListener('change', function (m) { if (m.matches) setDrawer(false); });

  document.querySelectorAll('[data-sidebar-collapse]').forEach(function (b) {
    var sync = function () {
      var collapsed = root.getAttribute('data-sidebar') === 'collapsed';
      b.setAttribute('aria-pressed', String(collapsed));
      b.setAttribute('aria-label', collapsed ? 'Бүйірлік мәзірді ашу' : 'Бүйірлік мәзірді жию');
    };
    sync();
    b.addEventListener('click', function () {
      var collapsed = root.getAttribute('data-sidebar') !== 'collapsed';
      if (collapsed) root.setAttribute('data-sidebar', 'collapsed'); else root.removeAttribute('data-sidebar');
      store.set('qadam-sidebar', collapsed ? 'collapsed' : 'expanded');
      sync();
    });
  });

  // ---------- Dropdown (details.dropdown) ----------
  var dropdowns = document.querySelectorAll('details.dropdown');
  dropdowns.forEach(function (d) {
    d.addEventListener('toggle', function () {
      if (d.open) dropdowns.forEach(function (o) { if (o !== d) o.open = false; });
      var s = d.querySelector('summary');
      if (s) s.setAttribute('aria-expanded', String(d.open));
    });
  });
  document.addEventListener('click', function (e) {
    dropdowns.forEach(function (d) { if (d.open && !d.contains(e.target)) d.open = false; });
  });
  document.addEventListener('keydown', function (e) {
    if (e.key !== 'Escape') return;
    dropdowns.forEach(function (d) { if (d.open) { d.open = false; var s = d.querySelector('summary'); if (s) s.focus(); } });
    if (root.classList.contains('drawer-open')) setDrawer(false);
  });

  // ---------- Құпиясөзді көрсету / жасыру ----------
  document.querySelectorAll('[data-password-toggle]').forEach(function (b) {
    var input = document.getElementById(b.getAttribute('aria-controls'));
    if (!input) return;
    b.addEventListener('click', function () {
      var show = input.type === 'password';
      input.type = show ? 'text' : 'password';
      b.setAttribute('aria-pressed', String(show));
      b.setAttribute('aria-label', show ? 'Құпиясөзді жасыру' : 'Құпиясөзді көрсету');
      b.querySelectorAll('[data-eye]').forEach(function (i) { i.hidden = (i.getAttribute('data-eye') === 'on') === show; });
    });
  });

  // ---------- Gamification хабарламалары (мәтінді сервер рендерлеген) ----------
  document.querySelectorAll('[data-toast]').forEach(function (toast) {
    var hide = function () { toast.classList.add('hide'); window.setTimeout(function () { toast.remove(); }, 350); };
    var close = toast.querySelector('[data-toast-close]');
    if (close) close.addEventListener('click', hide);
    window.setTimeout(hide, 9000);
  });

  // ---------- Тест таймері: сервер уақытына негізделген (тек көрсету; шек серверде тексеріледі) ----------
  var timer = document.querySelector('[data-expires-at]');
  if (timer) {
    var expiresAt = Date.parse(timer.getAttribute('data-expires-at'));
    var serverNow = Date.parse(timer.getAttribute('data-server-now') || '');
    var skew = isNaN(serverNow) ? 0 : serverNow - Date.now();
    var box = timer.closest('[data-timer-box]');
    var handle;
    var tick = function () {
      var left = Math.max(0, Math.floor((expiresAt - (Date.now() + skew)) / 1000));
      var m = String(Math.floor(left / 60)).padStart(2, '0');
      var s = String(left % 60).padStart(2, '0');
      timer.textContent = m + ':' + s;
      if (box) box.classList.toggle('warn', left > 0 && left <= 60);
      if (left === 0) {
        timer.classList.add('expired');
        if (box) box.classList.add('expired');
        window.clearInterval(handle);
        var note = document.querySelector('[data-timer-expired]');
        if (note) note.hidden = false;
      }
    };
    handle = window.setInterval(tick, 1000);
    tick();
  }

  // ---------- Тест: сұрақ навигациясы және жауап берілгендер саны ----------
  document.querySelectorAll('form[data-test-form]').forEach(function (form) {
    var questions = form.querySelectorAll('[data-question]');
    var counter = document.querySelector('[data-answered-count]');
    var bar = document.querySelector('[data-answered-bar]');
    var update = function () {
      var answered = 0;
      questions.forEach(function (q) {
        var done = !!q.querySelector('input:checked');
        if (done) answered++;
        var link = document.querySelector('[data-qnav="' + q.id + '"]');
        if (link) link.classList.toggle('answered', done);
      });
      if (counter) counter.textContent = String(answered);
      if (bar) bar.style.width = (questions.length ? Math.round(answered * 100 / questions.length) : 0) + '%';
      form.setAttribute('data-unanswered', String(questions.length - answered));
    };
    form.addEventListener('change', update);
    update();
  });

  // ---------- Қайталанатын submit-тен қорғау (сервер жағында да қорғау бар) ----------
  document.querySelectorAll('form[data-single-submit]').forEach(function (form) {
    form.addEventListener('submit', function (e) {
      if (e.defaultPrevented) return;
      window.setTimeout(function () {
        form.querySelectorAll('button[type="submit"]').forEach(function (b) { b.disabled = true; b.setAttribute('aria-busy', 'true'); });
      }, 0);
    });
  });

  // ---------- Растау терезесі (<dialog>) ----------
  var modal = null;
  function ensureModal() {
    if (modal) return modal;
    modal = document.createElement('dialog');
    modal.className = 'modal';
    modal.setAttribute('aria-labelledby', 'confirm-title');
    modal.setAttribute('aria-describedby', 'confirm-text');
    modal.innerHTML =
      '<form method="dialog">' +
      '<div class="modal-body"><div class="icon-chip warning" aria-hidden="true"><svg class="icon" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="m21.7 18-8-14a2 2 0 0 0-3.4 0l-8 14A2 2 0 0 0 4 21h16a2 2 0 0 0 1.7-3Z"/><path d="M12 9v4"/><path d="M12 17h.01"/></svg></div>' +
      '<div><h2 id="confirm-title">Әрекетті растаңыз</h2><p id="confirm-text"></p></div></div>' +
      '<div class="modal-actions"><button class="btn btn-ghost" value="cancel" data-confirm-cancel>Бас тарту</button><button class="btn" value="ok" data-confirm-ok>Растау</button></div>' +
      '</form>';
    document.body.appendChild(modal);
    return modal;
  }
  document.addEventListener('submit', function (e) {
    var form = e.target;
    if (!(form instanceof HTMLFormElement) || !form.hasAttribute('data-confirm')) return;
    if (form.dataset.confirmed === '1') { form.dataset.confirmed = ''; return; }
    e.preventDefault();
    e.stopImmediatePropagation();
    var submitter = e.submitter || null;
    var dlg = ensureModal();
    if (typeof dlg.showModal !== 'function') {
      if (window.confirm(form.getAttribute('data-confirm'))) { form.dataset.confirmed = '1'; form.requestSubmit(submitter); }
      return;
    }
    dlg.querySelector('#confirm-text').textContent = form.getAttribute('data-confirm');
    var ok = dlg.querySelector('[data-confirm-ok]');
    var danger = form.hasAttribute('data-confirm-danger');
    ok.className = danger ? 'btn btn-danger' : 'btn';
    ok.textContent = form.getAttribute('data-confirm-label') || 'Растау';
    dlg.returnValue = '';
    dlg.onclose = function () {
      if (dlg.returnValue === 'ok') { form.dataset.confirmed = '1'; form.requestSubmit(submitter); }
    };
    dlg.showModal();
    ok.focus();
  }, true);

  // ---------- «Артқа» батырмасы (қате беттері): тек тарих болса көрсетіледі ----------
  document.querySelectorAll('[data-history-back]').forEach(function (b) {
    if (window.history.length > 1) b.hidden = false;
    b.addEventListener('click', function () { window.history.back(); });
  });

  // ---------- Көшіру: код блогы және AI жауабы ----------
  function copyText(text, button) {
    var label = button.querySelector('[data-copy-label]') || button.lastChild;
    var done = function () {
      var old = label.textContent;
      label.textContent = 'Көшірілді';
      button.classList.add('copied');
      window.setTimeout(function () { label.textContent = old; button.classList.remove('copied'); }, 1500);
    };
    if (navigator.clipboard && navigator.clipboard.writeText) navigator.clipboard.writeText(text).then(done, function () { /* рұқсат жоқ */ });
  }
  document.addEventListener('click', function (e) {
    var codeBtn = e.target.closest('[data-copy-code]');
    if (codeBtn) {
      var wrap = codeBtn.closest('.code-wrap') || codeBtn.parentElement;
      var pre = wrap ? wrap.querySelector('pre') : null;
      copyText(pre ? pre.innerText : '', codeBtn);
      return;
    }
    var answerBtn = e.target.closest('[data-copy-answer]');
    if (answerBtn) {
      var content = answerBtn.parentElement.querySelector('.ai-content');
      copyText(content ? content.innerText : '', answerBtn);
    }
  });
})();
