// Qadam есеп графиктері. Деректер серверден data-chart атрибутындағы JSON ретінде келеді (inline script жоқ, CSP-safe).
// Графиктерде тек нақты есеп деректері; әр графиктің астында кестелік балама бар.
(function () {
  'use strict';
  if (typeof window.Chart === 'undefined') return;

  const palette = ['#7257f5', '#35c89b', '#f3a64f', '#58a9ee', '#ee6f8a', '#9a8cff'];
  const charts = [];

  function themeColors() {
    const style = getComputedStyle(document.body);
    return {
      text: style.getPropertyValue('--text').trim() || '#17172b',
      muted: style.getPropertyValue('--muted').trim() || '#77798e',
      line: style.getPropertyValue('--line').trim() || '#e9eaf2'
    };
  }

  function build(canvas) {
    let data;
    try { data = JSON.parse(canvas.getAttribute('data-chart')); } catch (e) { return; }
    if (!data || !Array.isArray(data.labels) || !Array.isArray(data.series)) return;
    const colors = themeColors();
    const round = data.type === 'doughnut';
    const reduced = window.matchMedia('(prefers-reduced-motion: reduce)').matches;
    const chart = new window.Chart(canvas, {
      type: data.type,
      data: {
        labels: data.labels,
        datasets: data.series.map((s, i) => ({
          label: s.label,
          data: s.values,
          backgroundColor: round ? palette : palette[i % palette.length] + (data.type === 'line' ? '33' : 'cc'),
          borderColor: round ? 'transparent' : palette[i % palette.length],
          borderWidth: data.type === 'line' ? 2 : 0,
          borderRadius: data.type === 'bar' ? 6 : 0,
          tension: 0.3,
          fill: data.type === 'line' && i === 0,
          pointRadius: data.labels.length > 40 ? 0 : 3
        }))
      },
      options: {
        responsive: true,
        maintainAspectRatio: false,
        animation: reduced ? false : { duration: 400 },
        plugins: {
          legend: { display: round || data.series.length > 1, labels: { color: colors.text } },
          title: { display: false }
        },
        scales: round ? {} : {
          x: { ticks: { color: colors.muted, maxRotation: 0, autoSkip: true }, grid: { color: colors.line } },
          y: { beginAtZero: true, ticks: { color: colors.muted, precision: 0 }, grid: { color: colors.line } }
        }
      }
    });
    charts.push(chart);
  }

  document.querySelectorAll('canvas[data-chart]').forEach(build);

  document.addEventListener('qadam:theme', () => {
    const colors = themeColors();
    charts.forEach((chart) => {
      if (chart.options.plugins && chart.options.plugins.legend) chart.options.plugins.legend.labels.color = colors.text;
      ['x', 'y'].forEach((axis) => {
        const scale = chart.options.scales && chart.options.scales[axis];
        if (scale) { scale.ticks.color = colors.muted; scale.grid.color = colors.line; }
      });
      chart.update('none');
    });
  });
})();
