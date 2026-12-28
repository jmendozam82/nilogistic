/* Validacion accesible en cliente con jQuery Validate (HU-025 E2/E3; WCAG 2.2 AA; CSP sin inline). */
(function ($) {
  'use strict';

  if (!$ || !$.validator) return;

  $.validator.addMethod('telefonoInternacional', function (value, element) {
    if (this.optional(element)) return true;
    var limpio = $.trim(value);
    if (limpio.length < 7 || limpio.length > 30) return false;
    if (!/^\+[0-9][0-9\s\-()]{6,28}$/.test(limpio)) return false;
    var digitos = limpio.replace(/\D/g, '');
    return digitos.length >= 7;
  }, 'Incluye el código de país (por ejemplo, +505 8888 8888) con entre 7 y 30 caracteres.');

  $.validator.addMethod('urlLinkedIn', function (value, element) {
    if (this.optional(element)) return true;
    var limpio = $.trim(value);
    if (!limpio) return true;
    try {
      var parsed = new URL(limpio);
      var host = parsed.hostname.toLowerCase();
      return parsed.protocol === 'https:' && (host === 'linkedin.com' || host.endsWith('.linkedin.com'));
    } catch (e) {
      return false;
    }
  }, 'Escribe un enlace válido de LinkedIn que comience con https://linkedin.com/...');

  $.validator.addMethod('correoCorporativo', function (value, element) {
    if (this.optional(element)) return true;
    var limpio = $.trim(value);
    return limpio.length <= 254 && /^[^@\s,;<>()\[\]\\]+@[^@\s,;<>()\[\]\\]+\.[^@\s,;<>()\[\]\\]+$/.test(limpio);
  }, 'Escribe un correo electrónico válido, por ejemplo nombre@empresa.com.');

  var $form = $('#form-solicitud-profesional');
  if (!$form.length) return;

  function limpiarResumenCliente() {
    var $resumen = $('#resumen-errores-cliente');
    $resumen.addClass('d-none').empty();
  }

  function mostrarResumenCliente(errorList) {
    var $resumen = $('#resumen-errores-cliente');
    if (!errorList || !errorList.length) {
      limpiarResumenCliente();
      return;
    }

    var total = errorList.length;
    var $titulo = $('<h2 class="h5 mb-2"></h2>').text(
      total === 1
        ? 'Revisa 1 campo antes de continuar'
        : 'Revisa ' + total + ' campos antes de continuar'
    );
    var $lista = $('<ul class="mb-0"></ul>');

    $.each(errorList, function (_, item) {
      var $el = $(item.element);
      var id = $el.attr('id');
      var etiqueta = $('label[for="' + id + '"]').first().text().replace(/\s*\*$/, '').trim() || id;
      var $enlace = $('<a></a>')
        .attr('href', '#' + id)
        .text(etiqueta + ': ' + item.message);
      $lista.append($('<li></li>').append($enlace));
    });

    $resumen.empty().append($titulo, $lista).removeClass('d-none').focus();
  }

  $form.validate({
    ignore: [],
    errorElement: 'div',
    errorClass: 'invalid-feedback d-block',
    highlight: function (element) {
      var $el = $(element);
      $el.addClass('is-invalid').attr('aria-invalid', 'true');
      var errorId = $el.attr('id') + '-cliente-error';
      var actual = ($el.attr('aria-describedby') || '').split(/\s+/).filter(Boolean);
      if (actual.indexOf(errorId) === -1) {
        actual.push(errorId);
        $el.attr('aria-describedby', actual.join(' '));
      }
    },
    unhighlight: function (element) {
      var $el = $(element);
      $el.removeClass('is-invalid').attr('aria-invalid', 'false');
      var errorId = $el.attr('id') + '-cliente-error';
      var actual = ($el.attr('aria-describedby') || '').split(/\s+/).filter(function (v) {
        return v && v !== errorId;
      });
      if (actual.length) {
        $el.attr('aria-describedby', actual.join(' '));
      } else {
        $el.removeAttr('aria-describedby');
      }
      $('#' + errorId).remove();
    },
    errorPlacement: function (error, element) {
      var id = element.attr('id');
      var errorId = id + '-cliente-error';
      error.attr('id', errorId).attr('aria-live', 'polite');
      $('#' + errorId).remove();

      var $servidor = $('#' + id + '-error');
      if ($servidor.length) {
        $servidor.hide();
      }

      if (element.attr('type') === 'checkbox') {
        error.appendTo(element.closest('.form-check'));
      } else {
        error.insertAfter(element);
      }
    },
    invalidHandler: function (_, validator) {
      mostrarResumenCliente(validator.errorList);
    },
    submitHandler: function (form) {
      limpiarResumenCliente();
      form.submit();
    },
    rules: {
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
    messages: {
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
  });
})(window.jQuery);
