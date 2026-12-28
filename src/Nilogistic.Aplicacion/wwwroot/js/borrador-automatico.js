(function () {
    'use strict';

    var TAMANO_MAXIMO_BYTES = 1048576;
    var codificadorUtf8 = typeof TextEncoder !== 'undefined' ? new TextEncoder() : null;

    function inicializarFormularioBorrador(raiz) {
        var formulario = raiz.closest('[data-borrador-formulario]') || raiz.closest('form');
        if (!formulario) {
            return;
        }

        var clave = raiz.getAttribute('data-clave') || '';
        var entidadId = raiz.getAttribute('data-entidad-id') || '';
        var versionActual = raiz.getAttribute('data-version-actual') || '';
        var usuario = raiz.getAttribute('data-usuario') || 'anonimo';
        var rutaLogin = raiz.getAttribute('data-ruta-login') || '/cuenta/iniciar-sesion';
        var rutaRetorno = raiz.getAttribute('data-ruta-retorno') || (window.location.pathname + window.location.search);
        var debounceMs = parseInt(raiz.getAttribute('data-debounce-ms') || '3000', 10);
        var intervaloMaximoMs = parseInt(raiz.getAttribute('data-intervalo-maximo-ms') || '30000', 10);

        var estadoEl = document.getElementById('nl-borrador-estado');
        var recuperacionEl = document.getElementById('nl-borrador-recuperacion');
        var recuperacionTituloEl = document.getElementById('nl-borrador-recuperacion-titulo');
        var conflictoTextoEl = document.getElementById('nl-borrador-conflicto-texto');
        var comparacionEl = document.getElementById('nl-borrador-comparacion');
        var btnAplicar = document.getElementById('nl-borrador-btn-aplicar');
        var btnDescartar = document.getElementById('nl-borrador-btn-descartar');
        var sesionEl = document.getElementById('nl-borrador-sesion');
        var enlaceLogin = document.getElementById('nl-borrador-enlace-login');
        var tamanoEl = document.getElementById('nl-borrador-tamano');
        var tamanoTextoEl = document.getElementById('nl-borrador-tamano-texto');

        var campos = Array.prototype.slice.call(formulario.querySelectorAll('[data-borrador-campo]'));
        var claveStorage = 'nl:borrador:' + usuario + ':' + clave + ':' + (entidadId || 'nuevo');
        var temporizadorDebounce = null;
        var temporizadorMaximo = null;
        var borradorPendiente = null;

        function anunciar(mensaje) {
            if (estadoEl) {
                estadoEl.textContent = mensaje;
            }
        }

        function obtenerTokenCsrf() {
            var campo = formulario.querySelector('input[name="__RequestVerificationToken"]');
            return campo ? campo.value : '';
        }

        function construirPayloadCampos() {
            var datos = {};
            campos.forEach(function (campo) {
                var nombre = campo.getAttribute('data-borrador-campo');
                if (nombre) {
                    datos[nombre] = campo.value || '';
                }
            });
            return datos;
        }

        function medirBytesUtf8(texto) {
            if (codificadorUtf8) {
                return codificadorUtf8.encode(texto).length;
            }
            return texto.length * 2;
        }

        function guardarRespaldoLocal(contenido, pendienteReautenticacion) {
            try {
                window.localStorage.setItem(claveStorage, JSON.stringify({
                    contenido: contenido,
                    versionBase: versionActual || null,
                    guardadoUtc: new Date().toISOString(),
                    pendienteReautenticacion: !!pendienteReautenticacion
                }));
            } catch (_err) {
                // Ignorar si almacenamiento local no esta disponible o lleno.
            }
        }

        function leerRespaldoLocal() {
            try {
                var raw = window.localStorage.getItem(claveStorage);
                return raw ? JSON.parse(raw) : null;
            } catch (_err) {
                return null;
            }
        }

        function limpiarRespaldoLocal() {
            try {
                window.localStorage.removeItem(claveStorage);
            } catch (_err) {
                // Ignorar.
            }
        }

        function ocultarAlertas() {
            if (tamanoEl) {
                tamanoEl.hidden = true;
            }
            if (sesionEl) {
                sesionEl.hidden = true;
            }
        }

        function mostrarExcesoTamano(mensaje) {
            if (tamanoTextoEl && mensaje) {
                tamanoTextoEl.textContent = mensaje;
            }
            if (tamanoEl) {
                tamanoEl.hidden = false;
            }
            anunciar(mensaje || 'El borrador supera el límite de 1 MB. Guarda de forma definitiva.');
        }

        function mostrarSesionExpirada(contenido) {
            guardarRespaldoLocal(contenido, true);
            if (enlaceLogin) {
                enlaceLogin.setAttribute('href', rutaLogin + '?retorno=' + encodeURIComponent(rutaRetorno));
            }
            if (sesionEl) {
                sesionEl.hidden = false;
            }
            anunciar('Tu sesión expiró. Tus cambios quedaron respaldados localmente.');
        }

        function construirComparacion(contenidoBorrador) {
            if (!comparacionEl) {
                return;
            }
            while (comparacionEl.firstChild) {
                comparacionEl.removeChild(comparacionEl.firstChild);
            }

            var hayDiferencias = false;
            campos.forEach(function (campo) {
                var nombre = campo.getAttribute('data-borrador-campo');
                if (!nombre || !Object.prototype.hasOwnProperty.call(contenidoBorrador, nombre)) {
                    return;
                }
                var valorActual = campo.value || '';
                var valorBorrador = String(contenidoBorrador[nombre] || '');
                if (valorActual === valorBorrador) {
                    return;
                }

                hayDiferencias = true;
                var etiqueta = campo.getAttribute('data-borrador-etiqueta') || nombre;
                var dt = document.createElement('dt');
                dt.textContent = etiqueta;

                var dd = document.createElement('dd');
                dd.textContent = 'Actual: «' + valorActual + '» · Borrador: «' + valorBorrador + '»';

                comparacionEl.appendChild(dt);
                comparacionEl.appendChild(dd);
            });

            comparacionEl.hidden = !hayDiferencias;
        }

        function mostrarRecuperacion(borrador, esConflicto) {
            borradorPendiente = borrador;
            if (!recuperacionEl) {
                return;
            }
            if (recuperacionTituloEl) {
                recuperacionTituloEl.textContent = esConflicto
                    ? 'Conflicto con una versión más reciente del registro.'
                    : 'Tienes un borrador guardado disponible para recuperar.';
            }
            if (conflictoTextoEl) {
                conflictoTextoEl.hidden = !esConflicto;
            }
            if (esConflicto) {
                construirComparacion(borrador.contenido || {});
            } else if (comparacionEl) {
                comparacionEl.hidden = true;
            }
            recuperacionEl.hidden = false;
        }

        function aplicarBorrador(borrador) {
            if (!borrador || !borrador.contenido) {
                return;
            }
            campos.forEach(function (campo) {
                var nombre = campo.getAttribute('data-borrador-campo');
                if (nombre && Object.prototype.hasOwnProperty.call(borrador.contenido, nombre)) {
                    campo.value = String(borrador.contenido[nombre] || '');
                }
            });
            if (recuperacionEl) {
                recuperacionEl.hidden = true;
            }
            limpiarRespaldoLocal();
            anunciar('Borrador recuperado.');
        }

        function construirUrlApi(subruta) {
            var baseUrl = '/api/v1/borradores/' + encodeURIComponent(clave) + (subruta || '');
            if (subruta) {
                return baseUrl;
            }
            var params = [];
            if (entidadId) {
                params.push('entidadId=' + encodeURIComponent(entidadId));
            }
            if (versionActual) {
                params.push('versionActual=' + encodeURIComponent(versionActual));
            }
            return params.length > 0 ? baseUrl + '?' + params.join('&') : baseUrl;
        }

        function limpiarTemporizadores() {
            if (temporizadorDebounce !== null) {
                window.clearTimeout(temporizadorDebounce);
                temporizadorDebounce = null;
            }
            if (temporizadorMaximo !== null) {
                window.clearTimeout(temporizadorMaximo);
                temporizadorMaximo = null;
            }
        }

        function ejecutarGuardado() {
            limpiarTemporizadores();
            ocultarAlertas();

            var contenido = construirPayloadCampos();
            var cuerpo = {
                entidadId: entidadId || null,
                versionBase: versionActual || null,
                contenido: contenido
            };

            var serializado = JSON.stringify(contenido);
            if (medirBytesUtf8(serializado) > TAMANO_MAXIMO_BYTES) {
                mostrarExcesoTamano('El borrador supera el límite de 1 MB y no puede guardarse automáticamente. Guarda el formulario de forma definitiva.');
                return Promise.resolve();
            }

            guardarRespaldoLocal(contenido, false);
            anunciar('Guardando borrador…');

            return window.fetch('/api/v1/borradores/' + encodeURIComponent(clave), {
                method: 'PUT',
                credentials: 'same-origin',
                headers: {
                    'Content-Type': 'application/json',
                    'RequestVerificationToken': obtenerTokenCsrf()
                },
                body: JSON.stringify(cuerpo)
            }).then(function (respuesta) {
                if (respuesta.status === 401) {
                    mostrarSesionExpirada(contenido);
                    return;
                }
                if (respuesta.ok) {
                    anunciar('Borrador guardado');
                    return;
                }
                return respuesta.json().catch(function () { return null; }).then(function (problema) {
                    if (problema && problema.codigo === 'tamano_excedido') {
                        mostrarExcesoTamano(problema.detail);
                        return;
                    }
                    anunciar('No se pudo guardar en el servidor; respaldo local conservado.');
                });
            }).catch(function () {
                anunciar('Sin conexión con el servidor; respaldo local conservado.');
            });
        }

        function programarGuardado() {
            guardarRespaldoLocal(construirPayloadCampos(), false);
            if (temporizadorDebounce !== null) {
                window.clearTimeout(temporizadorDebounce);
            }
            temporizadorDebounce = window.setTimeout(ejecutarGuardado, debounceMs);

            if (temporizadorMaximo === null) {
                temporizadorMaximo = window.setTimeout(ejecutarGuardado, intervaloMaximoMs);
            }
        }

        function descartarEnServidor() {
            limpiarTemporizadores();
            limpiarRespaldoLocal();
            return window.fetch(construirUrlApi('/descartar'), {
                method: 'POST',
                credentials: 'same-origin',
                headers: {
                    'Content-Type': 'application/json',
                    'RequestVerificationToken': obtenerTokenCsrf()
                },
                body: JSON.stringify({ entidadId: entidadId || null })
            }).then(function (respuesta) {
                if (respuesta.ok && recuperacionEl) {
                    recuperacionEl.hidden = true;
                    borradorPendiente = null;
                    anunciar('Borrador descartado.');
                }
            }).catch(function () {
                // Ignorar en silencio si falla.
            });
        }

        function cargarEstadoInicial() {
            var local = leerRespaldoLocal();
            window.fetch(construirUrlApi(''), {
                method: 'GET',
                credentials: 'same-origin',
                headers: { 'Accept': 'application/json' }
            }).then(function (respuesta) {
                if (respuesta.status === 401) {
                    if (local && local.contenido) {
                        mostrarSesionExpirada(local.contenido);
                    }
                    return null;
                }
                if (respuesta.status === 204 || !respuesta.ok) {
                    return null;
                }
                return respuesta.json();
            }).then(function (servidor) {
                if (servidor && servidor.contenido) {
                    var esConflicto = !!servidor.tieneConflicto;
                    var fechaServidor = Date.parse(servidor.actualizadoUtc || '') || 0;
                    var fechaLocal = local && local.guardadoUtc ? Date.parse(local.guardadoUtc) || 0 : 0;

                    if (local && local.pendienteReautenticacion && fechaLocal >= fechaServidor && !esConflicto) {
                        aplicarBorrador(local);
                        ejecutarGuardado();
                        return;
                    }

                    if (!esConflicto && local && local.pendienteReautenticacion) {
                        aplicarBorrador(servidor);
                        return;
                    }

                    mostrarRecuperacion({
                        contenido: servidor.contenido,
                        versionBase: servidor.versionBase
                    }, esConflicto);
                    return;
                }

                if (local && local.contenido) {
                    if (local.pendienteReautenticacion) {
                        aplicarBorrador(local);
                        ejecutarGuardado();
                    } else {
                        mostrarRecuperacion(local, false);
                    }
                }
            }).catch(function () {
                if (local && local.contenido) {
                    mostrarRecuperacion(local, false);
                }
            });
        }

        campos.forEach(function (campo) {
            campo.addEventListener('input', programarGuardado);
            campo.addEventListener('change', programarGuardado);
        });

        if (btnAplicar) {
            btnAplicar.addEventListener('click', function () {
                if (borradorPendiente) {
                    aplicarBorrador(borradorPendiente);
                    if (conflictoTextoEl && !conflictoTextoEl.hidden) {
                        ejecutarGuardado();
                    }
                }
            });
        }

        if (btnDescartar) {
            btnDescartar.addEventListener('click', function () {
                descartarEnServidor();
            });
        }

        formulario.addEventListener('submit', function () {
            limpiarTemporizadores();
            limpiarRespaldoLocal();
        });

        cargarEstadoInicial();
    }

    document.addEventListener('DOMContentLoaded', function () {
        var nodos = document.querySelectorAll('[data-borrador-raiz="true"]');
        Array.prototype.forEach.call(nodos, inicializarFormularioBorrador);
    });
})();
