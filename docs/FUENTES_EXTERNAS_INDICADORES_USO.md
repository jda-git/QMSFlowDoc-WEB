# Fuentes externas de indicadores

01/11/2026. Modelo técnico `FUE-TEC-1.0`, concordancia 1.29. Registro documental local; no importador ni cálculo institucional de indicadores.

Vía manual disponible por elección del usuario: botón **Registro manual con evidencia y firma**, `/quality/manual-indicators`. Registra agregados, contrato/evidencia fijados, contraste explícito, firma real y revisiones HMAC/PDF. Los cálculos locales son provisionales; no se activan desde el contrato ni desde MiniLIS. No exige ampliar el exportador para introducir datos manuales acreditados. Guía `REGISTRO_MANUAL_INDICADORES_USO.md`.

## Finalidad y acceso

Mejora Continua → Concordancia de indicadores → **Fuentes externas I-01/I-02/I-03/I-06/I-07/I-12**, ruta `/quality/indicator-sources`. Sin una entrada lateral duplicada. Cada código tiene un expediente con revisiones propias. Las seis tarjetas iniciales son guías técnicas, no registros creados automáticamente.

Sirve para concretar qué extracción o evidencia externa se necesitará antes de programar/validar su importación. No conecta SIL/HCE/citómetros, no carga ficheros ni observaciones asistenciales, no crea metas, resultados, actas o aprobaciones de indicadores. No sustituye IND-CIT-EVAL-001. Los límites/datos pendientes de concordancia siguen vigentes.

Lectura exige cuenta autenticada activa/no bloqueada, lectura de Calidad y Documentos. Registrar revisiones exige edición y aprobación de Calidad, lectura de Documentos y contraseña actual. El permiso de aprobación habilita la firma de esta declaración documental, no aprueba el indicador institucional. PDF exige lectura e impresión de ambos apartados. Retirar una definición exige además rol administrador actual de la base; no se confía en un rol antiguo del navegador.

## Contenido de la ficha

Seleccionar código; describir en todos los campos lo conocido o la brecha concreta pendiente:

1. Sistema/informe de origen y versión de formato, sin claves ni credenciales.
2. Responsable de extracción/conciliación y frecuencia.
3. Población, ámbito, canales/prestaciones y cómo documentar ausencia de actividad.
4. Unidad de recuento, clave técnica seudonimizada, duplicados y revisiones/versiones.
5. Periodo, corte, hitos/reloj y zona horaria. Distinguir fecha civil local de instante UTC y tratar los cambios de hora.
6. Inclusión/exclusión, universo completo y pendientes anteriores; no omitir desfavorables para mejorar un resultado.
7. Diccionario y correspondencias: campos, tipos, unidades, nulos y valores codificados. Describir el esquema, no pegar filas reales.
8. Controles de calidad: completitud, coherencia, errores, duplicados y conciliación con el origen.
9. Componentes y reglas separados, con referencia a la edición del cuadro/procedimiento, sin crear un catálogo normativo paralelo.
10. Minimización, seudonimización y permisos. No copiar identificadores de paciente, nombres, historias, FCS o secretos en textos ni PDF.
11. Evidencia, huella de extracción, conservación, custodia y dónde se controla el original.
12. Brechas, límites, acciones y responsable de resolución.

Vincular una versión **actual, aprobada y en vigor** del Gestor Documental como evidencia de la declaración. Al guardar se comprueban sus bytes frente a SHA-256. Que un documento esté aprobado no prueba que su contenido ni la población externa sean correctos: requiere contraste humano. La referencia del cuadro en borrador no se convierte en aprobada por seleccionarla o citarla en texto. Si falta evidencia, resolver su circuito documental sin aprobarla ficticiamente para poder guardar.

## Conclusiones y revisiones

**Brechas pendientes:** se puede conservar la ficha con comprobaciones pendientes explícitas; describir qué falta. Sin próxima revisión se marca brecha de actualidad. **Conciliación documental LOCAL declarada:** exige marcar expresamente los siete contrastes (población, mapeo, duplicados, tiempos, componentes, privacidad y ejemplo minimizado), con próxima revisión no vencida. No marcar actividades no realizadas. No habilita importación ni certifica archivos/población institucionales.

Al seleccionar una definición activa se pueden reutilizar textos y fecha prevista, pero conclusión, evidencia y las siete comprobaciones se dejan sin seleccionar para la nueva revisión. Una definición retirada no se precarga como activa. Firmar con motivo y contraseña conserva otra entrada, sin sobrescribir. Una fuente/evidencia cambiada obliga a actualizar antes de guardar/exportar.

Caducidad o cambio de estado/versión/huella de la evidencia o del modelo técnico impide considerar actual la conciliación, sin reescribir lo previamente firmado. La consulta comprueba metadatos, no lee cada archivo de evidencia; la comprobación de bytes se hace al registrar.

Retirada por admin: motivo y contraseña, identificando la definición activa. Conserva historia, no borra ni reactiva una definición anterior. Se puede registrar posteriormente una nueva definición mediante otro acto explícito.

## Particularidades y ejemplos ficticios

| Código | Ejemplo de contrato a definir, no formato ya aceptado |
| --- | --- |
| I-01 | Una muestra técnica una vez; varias incidencias se relacionan sin multiplicar la población. Recepción/periodo, elegibilidad, causa e impacto; no contar NC como muestras recibidas. |
| I-02 | Informe por prestación/urgencia con objetivo y reloj de ANX-CIT-010; emitidos y pendientes vencidos separados. Ejemplo de mapeo ficticio: campo inicio/final/corte y objetivo, sin usar fechas de alta QMS como TAT. |
| I-03 | Estudio original y repetición vinculada; planificación, causa y no evaluabilidad separadas. Una fila IQC no es un estudio asistencial repetido. |
| I-06 | Trazador elegido por riesgo, muestra-FCS-análisis-informe y etapas aplicables; evaluar el trazador una sola vez. La comprobación HMAC no sustituye esa cadena clínica. |
| I-07 | Un universo de comunicaciones requeridas con tiempos/evidencia y otro de rectificaciones prevenibles con impacto. No sumar sus tasas ni usar correos/Telegram de la centralita ambiental. |
| I-12 | Expedientes por canal/tipo, respuesta/cierre y pendientes anteriores; temas, mejora y efecto. El plazo de una acción CAPA no sustituye al de respuesta al usuario; contar quejas no mide satisfacción. |

Estos ejemplos orientan la documentación. Campos concretos, claves, formatos de extracción y criterios requieren acuerdo con la fuente real; no son contratos de importación aprobados por el programa.

El usuario ha aportado un paquete de MiniLIS propio 4.9.1.0 y confirma selección de un intervalo desde-hasta al descargar, no meses naturales obligatorios. Su recepción técnica conserva huellas/agregados/brechas, no filas ni originales. El usuario ha elegido completar los datos mediante registro manual acreditado en QMS, no ampliar ahora el exportador. Una futura integración automática requeriría mantener extremos, pertenencia/corte/zona, deduplicación y minimización del CSV de accesos; no se da por resuelta por existir un recibo técnico. Análisis separado: `CONCILIACION_MINILIS_4_9_1_PAQUETE.md`.

## PDF, auditoría y conservación

**PDF expediente e historial** imprime el código elegido: centro, emisor/emisión/captura, huella de consulta, límites, guía técnica, situación actual y todas las revisiones/retiradas. Cada revisión conserva modelo/guía fijados, campos, conclusión, contrastes, próxima revisión, evidencia, motivo, firma real y enlaces de secuencia. Un expediente vacío se imprime como pendiente, sin interpretar ausencia de actividad.

La actualidad se distingue de la declaración histórica. No se recertifican documentos antiguos ni se recalculan indicadores. HMAC autentica los registros y la auditoría de los bytes PDF; el PDF no incorpora firma digital ni cifrado/custodia definitiva. Si cambia fuente/historia/vigencia/permisos o falla la auditoría durante el render, no se entrega. Los registros son de solo anexado: correcciones por nueva revisión, no edición/borrado.

## Siguiente paso y aceptación reservada

Recepción técnica ya disponible: botón **MiniLIS · recepción técnica de paquetes desde-hasta**, ruta `/quality/minilis-packages`. Lee los once ficheros, verifica coherencia/huellas y permite conservar un recibo agregado con PDF, sin guardar originales ni filas o activar indicadores. No equivale a la importación/aceptación por contrato. Guía `RECEPCION_MINILIS_USO.md`.

Obtener diccionarios/exportaciones minimizadas con cabeceras y filas ficticias, sin datos de pacientes, identificadores reales, credenciales ni rutas sensibles. Concretar formato/origen, deduplicación, periodos/reloj, unidades/componentes, ausencias/errores y controles de reconciliación. Después programar y probar cada importador según ese contrato, con circuito de aceptación separado.

La formalización institucional, fuente/población completas, contraste con registros primarios, responsabilidades, frecuencias/cortes, reglas, metas, aprobación/entrada en vigor y custodia corresponden al laboratorio. Las pruebas técnicas no los realizan ni acreditan cumplimiento ISO.
