// Qadam AI UI көмекшілері (CSP: script-src 'self'; inline script жоқ). AI мәтіні серверде encode етілген — мұнда HTML құрылмайды.
(() => {
  'use strict';

  const setLoading = (form, loading) => {
    const submit = form.querySelector('button[type=submit]');
    const stop = form.querySelector('[data-ai-stop]');
    if (submit) {
      if (loading) {
        submit.dataset.originalHtml = submit.innerHTML;
        submit.textContent = submit.dataset.loadingText || 'Күтіңіз…';
      } else if (submit.dataset.originalHtml) {
        submit.innerHTML = submit.dataset.originalHtml;
      }
      submit.disabled = loading;
      submit.setAttribute('aria-busy', String(loading));
    }
    if (stop) stop.hidden = !loading;
  };

  document.querySelectorAll('form[data-ai-form]').forEach(form => {
    form.addEventListener('submit', event => {
      if (form.dataset.busy === '1') { event.preventDefault(); return; } // double submit
      form.dataset.busy = '1';
      if (!form.hasAttribute('data-ai-stoppable') || !window.fetch || !window.AbortController) { setLoading(form, true); return; }

      // Тоқтатуға болатын сұраныс: fetch + AbortController. Тоқтатылса, сервер RequestAborted арқылы provider шақыруын тоқтатады.
      event.preventDefault();
      const controller = new AbortController();
      const stop = form.querySelector('[data-ai-stop]');
      const onStop = () => controller.abort();
      stop?.addEventListener('click', onStop, { once: true });
      setLoading(form, true);
      fetch(form.action, { method: 'POST', body: new FormData(form), signal: controller.signal, credentials: 'same-origin', redirect: 'follow' })
        .then(response => {
          if (response.status === 429) throw new Error('Тым көп сұраныс. Бір минуттан кейін қайталаңыз.');
          if (response.status === 503) throw new Error('Кешірім өтінеміз, жасанды интеллект (AI) қазір жұмыс істеп тұрған жоқ.');
          if (!response.ok) throw new Error('Сұраныс орындалмады (' + response.status + ').');
          window.location.assign(response.url);
        })
        .catch(error => {
          form.dataset.busy = '';
          setLoading(form, false);
          const note = document.createElement('div');
          note.className = 'notice error';
          note.setAttribute('role', 'alert');
          note.textContent = error.name === 'AbortError' ? 'Сұраныс тоқтатылды. Хабарламаңызды «Қайта жіберу» арқылы жібере аласыз.' : error.message;
          form.prepend(note);
          if (error.name === 'AbortError') setTimeout(() => window.location.reload(), 1200);
        })
        .finally(() => stop?.removeEventListener('click', onStop));
    });
  });

  // Ctrl/Cmd + Enter — жіберу.
  document.querySelectorAll('#tutor-message').forEach(area => {
    area.addEventListener('keydown', e => {
      if (e.key === 'Enter' && (e.ctrlKey || e.metaKey)) { e.preventDefault(); area.form?.requestSubmit(); }
    });
  });

  document.querySelectorAll('[data-suggest]').forEach(button => {
    button.addEventListener('click', () => {
      const area = document.getElementById('tutor-message');
      if (!area || area.disabled) return;
      area.value = button.dataset.suggest || '';
      area.focus();
    });
  });

  // Көшіру және растау терезесі — site.js (бүкіл сайтқа ортақ).

  // Сұхбатты соңғы хабарламаға айналдыру.
  const log = document.getElementById('chat-log');
  if (log) log.scrollTop = log.scrollHeight;
})();
