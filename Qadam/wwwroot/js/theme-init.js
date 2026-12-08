// Qadam: <head> ішінде синхронды жүктеледі — тақырып пен sidebar күйін бет салынбай тұрып қояды (жыпылықтау болмайды).
// CSP: script-src 'self' — inline script қолданылмайды.
(function () {
  var root = document.documentElement;
  var theme = 'light';
  try {
    var saved = localStorage.getItem('qadam-theme');
    if (saved === 'dark' || saved === 'light') theme = saved;
    else if (window.matchMedia && window.matchMedia('(prefers-color-scheme: dark)').matches) theme = 'dark';
    if (localStorage.getItem('qadam-sidebar') === 'collapsed') root.setAttribute('data-sidebar', 'collapsed');
  } catch (e) { /* localStorage қолжетімсіз — әдепкі тақырып */ }
  root.setAttribute('data-theme', theme);
})();
