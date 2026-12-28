/* Validacion en cliente del formulario de alta de Empresa (HU-026). */
(function (window) {
  'use strict';
  if (!window.NilogisticSolicitud) return;

  window.NilogisticSolicitud.inicializar(
    '#form-solicitud-empresa',
    {
      RazonSocial: { required: true, maxlength: 200 },
      NombreComercial: { required: true, maxlength: 200 },
      Ruc: { required: true, rucLaxo: true },
      AreaLogisticaId: { required: true },
      SitioWeb: { maxlength: 500, sitioWebHttp: true },
      ContactoNombre: { required: true, maxlength: 150 },
      ContactoCargo: { required: true, maxlength: 120 },
      Correo: { required: true, correoCorporativo: true },
      Telefono: { required: true, telefonoInternacional: true },
      Mensaje: { maxlength: 500 },
      AceptaTerminosYPrivacidad: { required: true }
    },
    {
      RazonSocial: {
        required: 'Ingresa la razón social de la empresa.',
        maxlength: 'La razón social no puede superar 200 caracteres.'
      },
      NombreComercial: {
        required: 'Ingresa el nombre comercial.',
        maxlength: 'El nombre comercial no puede superar 200 caracteres.'
      },
      Ruc: {
        required: 'Ingresa el número RUC de la empresa.'
      },
      AreaLogisticaId: {
        required: 'Selecciona el sector o área logística.'
      },
      SitioWeb: {
        maxlength: 'El sitio web no puede superar 500 caracteres.'
      },
      ContactoNombre: {
        required: 'Ingresa el nombre del contacto principal.',
        maxlength: 'El nombre del contacto no puede superar 150 caracteres.'
      },
      ContactoCargo: {
        required: 'Ingresa el cargo del contacto principal.',
        maxlength: 'El cargo no puede superar 120 caracteres.'
      },
      Correo: {
        required: 'Ingresa el correo del contacto principal.'
      },
      Telefono: {
        required: 'Ingresa el teléfono con código de país.'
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
