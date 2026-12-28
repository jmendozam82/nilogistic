/* Base compartida de validacion accesible en cliente con jQuery Validate (HU-025, HU-026; WCAG 2.2 AA). */
(function (window, $) {
  'use strict';

  if (!$ || !$.validator) return;

  $.validator.addMethod('telefonoInternacional', function (value, element) {
    if (this.optional(element)) return true;
    var limpio = $.trim(value);
    if (limpio.length < 7 || limpio.length > 30) return false;
    if (!/^\+[0-9][0-9\s\-()]{6,28}$/.test(limpio)) return false;
    return limpio.replace(/\D/g, '').length >= 7;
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

  $.validator.addMethod('sitioWebHttp', function (value, element) {
    if (this.optional(element)) return true;
    var limpio = $.trim(value);
    if (!limpio) return true;
    if (/\s/.test(limpio)) return false;
    try {
      var parsed = new URL(limpio);
      var esquema = parsed.protocol === 'https:' || parsed.protocol === 'http:';
      return esquema && parsed.hostname.indexOf('.') !== -1;
    } catch (e) {
      return false;
    }
  }, 'Escribe una URL válida para el sitio web, por ejemplo https://empresa.com.');

  $.validator.addMethod('rucLaxo', function (value, element) {
    if (this.optional(element)) return true;
    var limpio = $.trim(value);
    return /^(?=.*[A-Za-z0-9])[A-Za-z0-9-]{6,30}$/.test(limpio);
  }, 'El RUC debe tener entre 6 y 30 caracteres (solo letras, números y guiones).');

  $.validator.addMethod('correoCorporativo', function (value, element) {
    if (this.optional(element)) return true;
    var limpio = $.trim(value);
    return limpio.length <= 254 && /^[^@\s,;<>()\[\]\\]+@[^@\s,;<>()\[\]\\]+\.[^@\s,;<>()\[\]\\]+$/.test(limpio);
  }, 'Escribe un correo electrónico válido, por ejemplo nombre@empresa.com.');

  function limpiarResumenCliente() {
    $('#resumen-errores-cliente').addClass('d-none').empty();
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

  window.NilogisticSolicitud = {
    inicializar: function (selectorForm, rules, messages) {
      var $form = $(selectorForm);
      if (!$form.length) return;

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
        rules: rules,
        messages: messages
      });
    }
  };
})(window, window.jQuery);
