/* Validacion en cliente del formulario de alta de Profesional (HU-025). */
(function (window) {
  'use strict';
  if (!window.NilogisticSolicitud) return;

  window.NilogisticSolicitud.inicializar(
    '#form-solicitud-profesional',
    {
      Nombres: { required: true, maxlength: 120 },
      Apellidos: { required: true, maxlength: 120 },
      Correo: { required: true, correoCorporativo: true },
      Telefono: { required: true, telefonoInternacional: true },
      DepartamentoId: { required: true },
      AreaLogisticaId: { required: true },
      AnosExperienciaRango: { required: true },
      LinkedinUrl: { maxlength: 500, urlLinkedIn: true },
      Mensaje: { maxlength: 500 },
      AceptaTerminosYPrivacidad: { required: true }
    },
    {
      Nombres: {
        required: 'Ingresa tus nombres.',
        maxlength: 'Los nombres no pueden superar 120 caracteres.'
      },
      Apellidos: {
        required: 'Ingresa tus apellidos.',
        maxlength: 'Los apellidos no pueden superar 120 caracteres.'
      },
      Correo: {
        required: 'Ingresa tu correo electrónico.'
      },
      Telefono: {
        required: 'Ingresa tu teléfono con código de país.'
      },
      DepartamentoId: {
        required: 'Selecciona tu ubicación o departamento.'
      },
      AreaLogisticaId: {
        required: 'Selecciona tu área logística de interés.'
      },
      AnosExperienciaRango: {
        required: 'Selecciona tus años de experiencia.'
      },
      LinkedinUrl: {
        maxlength: 'El enlace de LinkedIn no puede superar 500 caracteres.'
      },
      Mensaje: {
        maxlength: 'El mensaje no puede superar los 500 caracteres.'
      },
      AceptaTerminosYPrivacidad: {
        required: 'Debes aceptar los Términos y condiciones y la Política de privacidad para enviar tu solicitud.'
      }
    }
  );
})(window);
