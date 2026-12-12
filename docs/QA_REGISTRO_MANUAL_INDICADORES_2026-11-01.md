# QA del registro manual de indicadores

## Decisión y alcance

El usuario eligió la opción 2: introducir en QMS los agregados que no aporta suficientemente el paquete MiniLIS, con evidencia documental, firma y trazabilidad. No ampliar MiniLIS ni inventar campos/datos de sus PDF. Modelo IND-MAN-1.0, concordancia 1.29, ruta `/quality/manual-indicators`, enlazada desde Fuentes externas y MiniLIS sin duplicar el menú lateral. Guía `REGISTRO_MANUAL_INDICADORES_USO.md`.

Se contrastó la estructura con la extracción conservada de IND-CIT-EVAL-001 v2.1, especificación de implantación en borrador, no aprobación institucional. Se mantienen los seis códigos externos, las unidades y los componentes: I-01 muestras únicas; I-02 emitidos por prestación/urgencia y pendientes vencidos separados; I-03 unión analítica sin duplicados; I-06 trazadores por riesgo y brechas críticas; I-07 comunicaciones y rectificaciones como componentes separados; I-12 síntesis por canal/tipo, cohortes/pendientes y mejoras sin tasa de satisfacción.

## Implementación

Tabla append-only ManualIndicatorEntries: identidad del expediente/ámbito, secuencia, predecesor, acción, reglas/formulario/resultado/contrato/evidencia fijados en JSON, motivo y firma real. Índices únicos por expediente/secuencia, ámbito/secuencia y predecesor; FK de predecesor restrictiva. No edita/borra físicamente ni crea registros en QualityIndicators, fuentes clínicas o recibos MiniLIS.

Datos pendientes y no aplicables no producen porcentajes. Datos contrastados requieren todos los recuentos explícitos, seis comprobaciones, contrato documental vigente y evidencia actual/aprobada/en vigor. Al firmar se verifican bytes de la evidencia de datos y también de la del contrato si se calcula; no basta una huella en metadatos. Ceros, ausencias y D=0 diferentes, sin tasa perfecta ficticia. Validación de fechas, corte UTC, rangos, subconjuntos/uniones, mediana/P90 y conciliación de cohortes. Sin metas/semáforos aprobados automáticamente.

Corrección mediante nueva revisión; periodo/código/ámbito/dimensiones identificativas no se trasladan dentro del expediente. Duplicado exacto bloqueado; periodos solapados se muestran sin suma automática. Retirada y nueva aportación tras retirada solo admin; no se reactiva una revisión antigua. El editor reutiliza textos/cifras pero limpia estado, contrato, evidencia y seis contrastes. Nada se marca en nombre del laboratorio.

Permisos actuales Calidad/Documentos, cuenta activa/no bloqueada y contraseña al firmar; edición y aprobación de Calidad para registrar, admin adicional para retirar. PDF exige lectura/impresión de ambos. Auditoría HMAC de registros y emisión con digest de bytes exactos. Cambios de historia/fuentes/evidencia/día/reglas o permisos y fallo de firma impiden la entrega. La consulta muestra actualidad separada, no recalcula historias ni recertifica archivos antiguos.

## Pruebas técnicas antes de regresión definitiva

Primera batería manual: 64 correctas. Ampliación: 214 casos, 213 correctos y un fallo en la prueba de texto por argumentos invertidos de Assert.Contains; corregido el test, no ocultado el resultado. Añadida prueba de contrato alterado mientras la evidencia de datos sigue correcta.

Batería ampliada verificada: **215 correctas, 0 fallos/omisiones, 43 s**, `targeted-verified.trx`, incluyendo contratos, MiniLIS y concordancia. Eliminadas las dos advertencias de nulabilidad introducidas en pruebas; recompilación sin errores ni advertencias propias nuevas (permanecen las heredadas).

Se inició una regresión completa y se interrumpió expresamente al detectar una mejora de maquetación; no se declara válida esa ejecución ni se confunde con un fallo funcional. Tras compactar el PDF sin tocar reglas/cifras/letra ni plantilla común, batería manual **73 correctas, 0 fallos/omisiones, 26 s**, `compact.trx`. La regresión definitiva y el despliegue constan a continuación.

## PDF

La inspección inicial detectó páginas con solo la evidencia. Reagrupadas identidad/periodo, reglas/cifras/resultado, fuente/interpretación y contrastes/contrato/evidencia. Los ejemplos de una revisión I-01/I-02/I-03/I-06/I-07 pasan de tres a dos A4. I-12 con dos revisiones conserva cinco A4 por su desglose e historial. Se conservan todos los datos, unidades, reglas y referencias; no se reducen fuentes ni se modifica el renderizador compartido.

Quince páginas de los seis perfiles manuales y siete de concordancia 1.29 renderizadas e inspeccionadas completas, sin recortes ni solapamientos. Se verifican también texto, cabeceras, pies, paginación, márgenes exteriores y ausencia de contraseña/marcadores privados ficticios de origen. Artefactos ficticios en scratch ignorado por Git, no evidencia clínica de producción. Verificación definitiva repetible en `scratch/manual-indicators-qa/check_outputs.py`.

## Copia y migración ensayada

Copia SQLite consistente `scratch/manual-indicators-qa/before-manual.db`, SHA-256 `766A264BA5917C38B9ED8B73AB3CAFDED080238BF90DC76F69A167E902D6AC10`. No se copian ni regeneran claves. Auditoría real previa válida: 132 eventos, 35 históricos recuperados, checkpoint `48b42eb0-77aa-4f5a-a407-ceb1ad61fbad`.

Migración `20261031192626_AddManualIndicatorEntries` ensayada sobre clon: 142 tablas originales con esquema/filas preservados, 143 actuales, nueva tabla vacía, quick_check=ok y comprobación de claves foráneas sin variación. Modelo sin cambios pendientes. No crear datos reales de prueba ni aprobar documentos para validar el circuito. Aplicación detenida exclusivamente por ruta validada (PID 21868) para recompilar.

## Regresión y despliegue definitivos

01/11/2026: **2306 pruebas correctas, 0 fallos, 0 omisiones**, 8 min 20 s; `scratch/manual-indicators-qa/compliance-final.trx`. Contraste TRX: total/ejecutadas/correctas 2306, fallidas/no ejecutadas 0. Incremento de 73 casos sobre los 2233 anteriores. No se editó código durante esta ejecución; solo documentación e inspecciones de artefactos. Compilación del PDF compacto sin errores y solo una advertencia heredada de plataforma en el proyecto recompilado; las advertencias previas de la solución no se consideran resueltas.

PDF definitivos regenerados al terminar, mismos recuentos de páginas (15 de perfiles manuales y 7 de concordancia). Comprobaciones de texto/cabeceras/pies/paginación/márgenes/privacidad repetidas en las 22 páginas, correctas. La compactación no cambia datos, reglas, fuentes, firmas ni la plantilla compartida.

Preservación previa real repetida: 142 tablas originales sin cambios desde la copia. Migración REAL aplicada después de la regresión: 142 tablas anteriores con esquema/filas conservados, 143 actuales, ManualIndicatorEntries vacía, quick_check=ok y claves foráneas sin variación. Repetido después del arranque, correcto. Se mantiene el recibo MiniLIS del operador; no se han firmado datos manuales reales, aprobado documentos ni creado indicadores de prueba.

Auditoría antes/después de migración y después de arranque válida: 132 eventos, 35 históricos recuperados, mismo checkpoint. Metadatos de secretos sin variación, sin mostrar contenido: audit-hmac.key 44 bytes, 24/07/2026 15:24:23; ancla 14297 bytes, 27/10/2026 16:53:38. No se han copiado ni regenerado claves.

Reinicio oculto: lanzador dotnet PID 24196, aplicación PID 1404 validada por ruta, HTTPS7130, base y claves existentes. Login 200; `/quality/manual-indicators`, `/quality/indicator-sources` y `/quality/minilis-packages` redirigen 302 al login sin sesión. Registro de errores vacío; sin entradas fail/crit. Permanecen avisos heredados de filtros globales EF/relaciones requeridas, recuperación histórica y certificado de desarrollo no confiable. No se ha modificado la confianza del certificado.

Sin commit ni push en esta fase. Desarrollo manual terminado; la aceptación y los contrastes reales siguientes permanecen reservados al laboratorio.

## Comprobaciones reservadas

El laboratorio debe contrastar poblaciones, causas/uniones, reloj/objetivos/corte, selección de trazadores, comunicaciones, canales, fuente/evidencia primaria, responsables y medidas, y aprobar/aceptar su configuración. Las pruebas automáticas no son esas comprobaciones ni certificación ISO. La vía manual es funcional sin requerir que MiniLIS genere campos hoy ausentes; no convierte sus resúmenes en indicadores institucionales.
