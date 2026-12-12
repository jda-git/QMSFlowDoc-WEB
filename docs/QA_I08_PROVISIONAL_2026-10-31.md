# QA técnico I-08 provisional

31/10/2026. Regla `I08-TEC-1.0`, concordancia 1.25. Guía `CAPA_I08_PROVISIONAL_USO.md`. IND-CIT-EVAL-001 2.1 BORRADOR es la especificación aportada, no una aprobación institucional. Las comprobaciones reales quedan reservadas al laboratorio.

## Definición confirmada e implementación

El usuario confirma como cierre **verificación favorable y conciliación de la ficha**. La fecha se deriva del hito más tardío entre verificación declarada y conciliación REAL específica vinculada a esa verificación. No admite fechas/evidencias manuales alternativas ni deduce cierre desde VERIFIED, CompletedAt o cierre de NC. La selección inicial de definición no marca comprobaciones ni valora cierres automáticamente. Se pueden conservar pendientes sin tasa.

Ruta protegida `/quality/i08`, desde preparación documental CAPA. D por objetivo ORIGINAL, nunca por prórroga/DueDate; conserva anteriores, sin original, archivadas/canceladas y recurrencias. N exige eficacia estructurada actual, criterios revisados, ausencia de recurrencia observada, independencia, fuente y conciliación actuales, fechas coherentes y firmas reales en plazo original. Política temporal conservadora por día civil Madrid, incluidas las transiciones de hora. No reconstruye un cierre histórico desde una fuente actual.

Sin archivo administrativo autorizado, inventario local actual/conciliado, originales o contraste individual completo no se presenta porcentaje. Casos abiertos/no eficaces/tardíos permanecen en D. D=0 no equivale a 100%. No modifica CAPA/NC ni crea metas/aprobaciones de indicadores. Fuente almacenada con IDs/fechas/estados/huellas, sin copiar narrativas clínicas de NC, descripción CAPA o texto heredado de eficacia.

Capturas inmutables de reglas, fuentes, contraste, resultado, evidencia, autor, motivo y firma real, vinculadas a la auditoría HMAC y protegidas contra edición/borrado ORM. Alteraciones SQL/borrados se detectan. Lectura Calidad+Documentos; guardar requiere edición/aprobación de Calidad, contraseña y evidencia vigente con bytes comprobados, también de fuentes computables e inventario conciliado. Archivo/historia completa restringido a admin. PDF previo/histórico con revalidación de fuente/permisos tras render y auditoría de bytes exactos; no firma digital ni cifra automáticamente el PDF.

## Pruebas dirigidas

Primera tanda: 53 correctas y tres fallos en pruebas de revocación que usaban rol administrador, con bypass de permisos previsto en el sistema. Ajustado el montaje de esos casos para usar rol no administrativo y ámbito parcial; se conserva prueba independiente de pérdida de rol admin durante impresión de archivo. No se modifica la política general de permisos.

Tanda definitiva: **58 superadas, 0 fallos/omisiones, 1 min 13 s** (`i08-final.trx`). Motor: denominador/original/prórrogas, archivos/canceladas, sin original, cierre sin valorar/abierto, eficacia/independencia/recurrencias, firmas reales tardías, definición confirmada sin contraste automático, rechazo de fecha manual, hito más tardío y medianoche Madrid tras cambio de hora. Integración: captura inmutable sin mutación nativa/indicador, definición pendiente, retirada de inventario, recurrencia nueva, datos inválidos, ámbito/historia, ORM/SQL/borrado, bytes/firma sin parciales, identidad/contraseña/permisos, revocación/concurrencia/fallo de auditoría PDF, privacidad, HTML y ruta autorizada.

Compilación final: 0 errores; recompilación de proyectos con 10 advertencias heredadas, posterior incremental con 0 advertencias. No se afirma que las advertencias históricas de toda la solución hayan desaparecido.

PDF QA guardado (4 A4) y consulta previa (3 A4), renderizados e inspeccionados completos. Reglas/definición, N/D/bloqueos, fuentes, firmas, eficacia/conciliación y contraste legibles, sin solapamientos ni recortes. También revisadas las 7 A4 de concordancia 1.25 con la definición actualizada. Comprobación adicional de texto/cabeceras/pies/paginación y márgenes exteriores en las 14 páginas. Artefactos ficticios en `scratch/capa-i08-qa`, ignorado por Git.

## Migración

Copia consistente previa `before-capa-i08.db`, SHA-256 `EE58D19A1516AC3AC97E8441161B77DE4849B8BA4A28A2DAF1CD7C476EAF5F40`. Sin copiar/regenerar claves. Migración `20261031122931_AddCapaIndicatorCalculations`, solo tabla `CapaIndicatorCalculations` e índice por periodo/ámbito. Clon: esquema y filas de las 139 tablas anteriores conservados, 140 actuales, tabla nueva vacía; quick_check=ok, foreign_key_check sin variación, modelo sin cambios pendientes.

Auditoría real previa válida: 128 eventos, 35 históricos recuperados, checkpoint `48b42eb0-77aa-4f5a-a407-ceb1ad61fbad`. Clave/ancla conservan metadatos (44 bytes, 24/07/2026 15:24:23; 14297 bytes, 27/10/2026 16:53:38), sin mostrar contenido.

## Validación final y despliegue

Batería completa definitiva: **2102 superadas, 0 fallos/omisiones, 11 min 56 s**, `compliance-final.trx`. Contadores TRX contrastados: total/ejecutadas/correctas 2102, fallidas/no ejecutadas 0. No se modificó código durante esa ejecución; solo documentación y comprobaciones de artefactos.

Migración REAL aplicada: esquema y filas de las 139 tablas anteriores preservados, 140 actuales, `CapaIndicatorCalculations` vacía; quick_check=ok y foreign_key_check sin variación. Conservación repetida después de arrancar, correcta. No se han creado capturas, aprobaciones o registros de prueba en la base real.

El primer intento de reinicio no se ejecutó por indisponibilidad del servicio de revisión automática de autorizaciones. Tras la continuación del usuario se repitió por el mismo control, sin eludirlo, y el arranque fue autorizado. Lanzador oculto PID 11324, aplicación PID 26504, HTTPS 7130, base existente y claves existentes. Login 200; `/quality/i08` y `/quality/capa-preparation` devuelven 302 al login sin sesión. La primera comprobación desde el entorno restringido no pudo alcanzar el servidor (000); la comprobación local autorizada confirmó los estados anteriores.

Salida de error de arranque vacía. Permanecen avisos heredados de recuperación histórica y certificado de desarrollo no confiable; no se ha alterado su confianza. Auditoría posterior válida: 128 eventos, 35 históricos recuperados, mismo checkpoint. Clave/ancla mantienen los metadatos previos. Sin commit ni push en esta fase. Este QA acredita pruebas técnicas, no aceptación institucional.

## Reservado al laboratorio

Formalización institucional de definición/política temporal; contraste real de población/maestro/archivo, originales, implantación/eficacia/independencia, observación y recurrencias, fuentes/evidencia primaria y custodia. Responsables, frecuencia/corte, metas/alertas, aprobación/entrada en vigor y acta de aceptación. La confirmación de diseño y las pruebas automáticas no realizan esas comprobaciones ni acreditan cumplimiento ISO.
