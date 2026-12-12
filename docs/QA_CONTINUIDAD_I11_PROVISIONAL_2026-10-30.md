# QA técnico: cálculo I-11 provisional

30/10/2026. Regla `I11-TEC-1.0`; concordancia 1.22. Guías `CONTINUIDAD_I11_PROVISIONAL_USO.md` y `PENDIENTES_DESARROLLO_INDICADORES.md`. No aprobación institucional ni comprobación de registros reales del laboratorio.

## Implementación

Ruta protegida `/continuity/i11`, enlazada desde conciliación conjunta sin otra entrada lateral. Datos tipados de activaciones/simulacros, fuentes fijadas, originales aplicables/primeros/correcciones, revisión documental y desempeño RTO/RPO separados. Numerador documental en plazo y denominador de cohorte conocida, incluidos cancelados/retirados/no ejecutados/no recuperados; anteriores, futuros y sin original conservados. Firma REAL y revisión declarada se comparan con el original por día civil Madrid y no pueden ser futuras. No aplica prórrogas como originales ni interpreta textos libres como resultados.

Proporción siempre provisional; bloqueada si D=0, falta algún original o conciliación actual revisada con limitaciones/maestro/casos contrastados declarativamente. Periodos en curso y casos aún no vencidos explícitos. No se crean indicadores institucionales ni metas, se cambian fuentes/cierres o se acreditan completitud/recuperación satisfactoria. Interpretación técnica de no ejecutado/no recuperado documentariamente revisables, expresamente provisional y versionada, no decisión institucional inventada.

Capturas inmutables con periodo, reglas exactas/especificación/huella, entradas técnicas seguras e IDs de fuente/conciliación/revisión, resultado, evidencia, motivo, firma real y autor. Sin copiar narrativas clínicas nativas ni pacientes/estudios/manuales. Auditoría HMAC exacta y guardas ORM de modificación/borrado; lectura contrasta identidad/contenido/historia. Nuevas fuentes/reglas señalan desactualización sin recalcular ni sobrescribir capturas anteriores.

Guardar requiere permisos vigentes Calidad edición+aprobación y Documentos lectura, contraseña, motivo y evidencia aprobada/actual/en vigor con bytes verificados. PDF de consulta actual o cálculo guardado, con reglas legibles en castellano, bloqueos, N/D, desempeño y detalle por caso/fechas. PDF histórico no recalcula ni recertifica evidencia antigua. Revalida permisos y huella después de renderizar, audita SHA-256 de bytes exactos e impide entregar en concurrencia/revocación/fallo de firma. No firma digitalmente ni cifra el PDF.

## Pruebas automáticas

54 dirigidas iniciales: 54 superadas, 0 fallos/omisiones, 33 s (`i11-targeted.trx`). Motor: separación documentación/fallo medido, 9 requisitos faltantes sin exclusión de D, 4 bloqueos de conciliación/contraste, sin original, D=0, anteriores/atrasos/futuros/no vencidos, ambas fechas reales/declaradas futuras/tardías, medianoche Madrid/DST, negativos sin métricas ficticias, redondeo, aplicabilidad explícita y duplicados. Integración: fuentes tipadas, firma tardía no ocultable, captura/inmutabilidad/ausencia de mutación de fuentes o indicadores, bloqueados guardables sin auto-revisión, cambios de fuente/historia/periodo, ORM/SQL/manipulación/borrado, evidencia/bytes/firma sin parciales, autenticación/contraseña/permisos, revocación/concurrencia PDF, privacidad/canarios, PDF/bytes y HTML/ruta protegida. Casos no ejecutado y no recuperado explícitos, sin convertirlos en éxito.

Batería completa: **1946 superadas, 0 fallos/omisiones, 7 min 42 s** (`compliance-final.trx`). Después solo se mejoró la presentación de reglas/evidencias/etiquetas de PDF, sin cambiar reglas de cálculo/persistencia/permisos. Compilación final limpia no incremental: 0 errores, 14 advertencias heredadas, ninguna propia. Sobre ese binario final se repiten las 54 pruebas I-11: **54 superadas, 0 fallos/omisiones, 35 s** (`i11-final.trx`), con aserciones adicionales de reglas legibles sin escapes Unicode literales y fecha declarada visible.

Revisión visual FINAL: 12 páginas A4 de tres informes I-11 (consulta bloqueada 4, cálculo histórico 5, proporción provisional con fallo RPO separado 3), renderizadas e inspeccionadas. Reglas estructuradas en castellano, no JSON escapado. Concordancia 1.22: otras 7 páginas inspeccionadas. Sin solapamientos/recortes; márgenes exteriores superiores/izquierdos blancos y cabeceras presentes comprobados también programáticamente. Solo artefactos QA, no documentos institucionales. Directorio `scratch/continuity-i11-qa`, ignorado por Git, incluida copia SQLite y PDF.

## Migración y conservación

Copia consistente SQLite `before-continuity-i11.db`, SHA-256 `2349E45BB501AFC376049EDE8745D53D767F831698F148716602D68255EA6DF9`. No copia/regeneración de claves. Migración `20261030221444_AddContinuityI11Calculations`: únicamente tabla `ContinuityIndicatorCalculations` e índice de periodo. Ensayada en clon antes de la base real. En ambos, esquema/filas de las 136 tablas anteriores conservados; 137 tablas actuales; nueva tabla vacía; quick_check=ok y foreign_key_check sin variación. Modelo sin cambios pendientes. Conservación repetida tras arranque, correcta.

Auditoría real antes/después: válida, 127 eventos, 35 históricos recuperados, checkpoint `48b42eb0-77aa-4f5a-a407-ceb1ad61fbad`. Clave/ancla mantienen tamaño/fechas previos (44 bytes, 24/07/2026 15:24:23; 14297 bytes, 27/10/2026 16:53:38), sin mostrar contenido. Web reiniciada con lanzador PID 7420, HTTPS7130: login 200; I-11 y conciliación redirigen 302 al login sin sesión. Arranque correcto, conserva aviso de certificado de desarrollo no confiable y aviso histórico de recuperación; no se cambió confianza del certificado. Sin cálculos/aprobaciones de prueba en base real. Sin commit/push en esta fase.

## Reservado al laboratorio

Contraste real de maestros/población/originales/objetivos/hitos/evidencia, aceptación con operadores, interpretación definitiva de numerador/negativos, procedimientos/independencia, responsables, configuración/metas, aprobación/entrada en vigor y custodia. No se ejecutan ni dan por aprobadas esas comprobaciones en nombre del laboratorio. Los otros desarrollos pendientes están separados de esas comprobaciones en la guía de pendientes.
