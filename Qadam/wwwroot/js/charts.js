// Qadam есеп графиктері. Деректер серверден data-chart атрибутындағы JSON ретінде келеді (inline script жоқ, CSP-safe).
// Графиктерде тек нақты есеп деректері; әр графиктің астында кестелік балама бар.
(function () {
  'use strict';
  if (typeof window.Chart === 'undefined') return;

  const charts = [];
  const css = (name, fallback) => getComputedStyle(document.documentElement).getPropertyValue(name).trim() || fallback;

  // Түстер дизайн-токендерден алынады: тақырып ауысқанда графиктер де жаңарады.
  function palette() {
    return [css('--primary', '#635BDB'), css('--secondary', '#0EA5A4'), css('--warning-strong', '#F59E0B'),
      css('--info', '#2563EB'), css('--c-web', '#DB2777'), css('--success-strong', '#22A55B')];
  }

  function themeColors() {
    return {
      text: css('--text', '#111827'),
      muted: css('--text-2', '#64748B'),
      line: css('--border', '#E2E8F0'),
      surface: css('--surface', '#FFFFFF')
    };
  }

  if (window.Chart.defaults) {
    window.Chart.defaults.font.family = css('--font', 'Inter, system-ui, sans-serif');
    window.Chart.defaults.font.size = 12;
  }

  function datasets(data) {
    const colors = palette();
    const round = data.type === 'doughnut';
    return data.series.map((s, i) => ({
      label: s.label,
      data: s.values,
      backgroundColor: round ? colors : colors[i % colors.length] + (data.type === 'line' ? '26' : 'D9'),
      borderColor: round ? themeColors().surface : colors[i % colors.length],
      borderWidth: round ? 2 : data.type === 'line' ? 2 : 0,
      borderRadius: data.type === 'bar' ? 6 : 0,
      tension: 0.3,
      fill: data.type === 'line' && i === 0,
      pointRadius: data.labels.length > 40 ? 0 : 3
    }));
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
      data: { labels: data.labels, datasets: datasets(data) },
      options: {
        responsive: true,
        maintainAspectRatio: false,
        animation: reduced ? false : { duration: 400 },
        plugins: {
          legend: { display: round || data.series.length > 1, labels: { color: colors.text, usePointStyle: true, boxWidth: 8 } },
          title: { display: false },
          tooltip: { backgroundColor: colors.text, titleColor: colors.surface, bodyColor: colors.surface, padding: 10, cornerRadius: 8 }
        },
        scales: round ? {} : {
          x: { ticks: { color: colors.muted, maxRotation: 0, autoSkip: true }, grid: { color: colors.line } },
          y: { beginAtZero: true, ticks: { color: colors.muted, precision: 0 }, grid: { color: colors.line } }
        }
      }
    });
    chart.$qadam = data;
    charts.push(chart);
  }

  document.querySelectorAll('canvas[data-chart]').forEach(build);

  document.addEventListener('qadam:theme', () => {
    const colors = themeColors();
    charts.forEach((chart) => {
      const fresh = datasets(chart.$qadam);
      chart.data.datasets.forEach((d, i) => { d.backgroundColor = fresh[i].backgroundColor; d.borderColor = fresh[i].borderColor; });
      if (chart.options.plugins && chart.options.plugins.legend) chart.options.plugins.legend.labels.color = colors.text;
      if (chart.options.plugins && chart.options.plugins.tooltip) {
        chart.options.plugins.tooltip.backgroundColor = colors.text;
        chart.options.plugins.tooltip.titleColor = colors.surface;
        chart.options.plugins.tooltip.bodyColor = colors.surface;
      }
      ['x', 'y'].forEach((axis) => {
        const scale = chart.options.scales && chart.options.scales[axis];
        if (scale) { scale.ticks.color = colors.muted; scale.grid.color = colors.line; }
      });
      chart.update('none');
    });
  });
})();
