/* Evento analitico de solicitud enviada con consentimiento previo (HU-025 / HU-066). */
(function () {
  var marcador = document.getElementById('solicitud-alta-confirmada');
  if (!marcador) return;

  var tipo = marcador.getAttribute('data-tipo-solicitud') || 'Profesional';
  if (typeof window.gtag === 'function') {
    window.gtag('event', 'solicitud_enviada', { tipo: tipo });
  }
})();
