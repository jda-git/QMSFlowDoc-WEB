# QA de programación de simulacros

30/10/2026. Versión técnica 1.0; concordancia 1.15. IND-CIT-EVAL-001 2.1 continúa como especificación en borrador, sin aprobación/entrada en vigor inventadas.

## Implantación

Ruta autenticada /continuity/drills, botón desde Continuidad, sin entrada lateral duplicada. Planes locales con código único y fechas originales de ejecución/revisión-cierre inmutables; revisiones con nuevas fechas actuales y justificación de reprogramación. Cohorte original, anteriores/posteriores y retiradas conservados. Objetivos RTO/RPO separados por aplicabilidad, definición/reloj/fuente; RPO cero permitido si aplica, RTO positivo; sin mediciones/resultados ni porcentaje I-11. No crea activaciones ni cambia contingencias/equipos/indicadores.

Lectura Calidad+Documentos; registro edición/aprobación de Calidad y lectura documental con contraseña actual; PDF impresión de ambas. Retirada/reactivación solo administrador. Estado/roles actuales, originales/entradas protegidos por ORM, identidad/contenido/secuencia/cabecera contrastados con auditoría HMAC. Evidencia actual/aprobada/en vigor y verificación de bytes al registrar. Exportación revalida permisos/fuentes después de render y audita SHA-256 exacto antes de entregar.

## Pruebas

31 casos dirigidos nuevos superados (24 s): alta sin ejecución ficticia; reprogramación conserva cohorte e historia; código y dos originales inmutables; datos/fechas/objetivos inválidos sin escrituras parciales; pendientes/no aplicables explícitos; retirada/reactivación admin; manipulación SQL/ORM/cabecera; cambio de metadata y decisión desactualizada; fallo de firma y bytes incorrectos; anonimato/contraseña/permiso/cuenta; revocación durante render; revisión concurrente; contenido y huella exacta del PDF; HTML y ruta autenticada. Simulacros en memoria, no decisiones en base real. Batería completa: 1691 superadas, 0 fallos, 0 omisiones, 5 min 1 s; compliance-full.trx. Compilación correcta, con advertencias heredadas (async/plataforma/nulabilidad y SQL en pruebas anteriores), sin nuevas propias de este módulo.

## Migración y conservación

Copia consistente before-drills.db en scratch/continuity-drills-qa, SHA-256 803E67E7AF6123EB8EEC1B190DC78B641315971D777A759646FC64325B12ED5F. Sin copiar claves. Migración 20261030185748_AddContinuityDrills: solo ContinuityDrillRecords/Entries, índices únicos, FK restrictivas. Clon y base REAL validados: 126 tablas previas con esquema y filas conservados, 128 actuales, nuevas vacías, quick_check=ok y foreign_key_check sin variación; conservación repetida tras arranque, correcta. Modelo EF sin cambios pendientes. Auditoría real válida: 127 eventos, 35 históricos recuperados, recuperación 48b42eb0-77aa-4f5a-a407-ceb1ad61fbad. Claves/ancla sin regenerar ni copiar; metadatos conservados. Lanzador web PID 12680, HTTPS7130: login 200 y rutas /continuity/drills y /continuity 302 a login sin sesión. Sin errores de arranque; permanecen avisos heredados de filtros EF, recuperación histórica y certificado de desarrollo no confiable, sin cambiar su confianza.

## PDF

Ficha reprogramada: 3 páginas A4; tras retirada: 4 páginas A4, todas renderizadas e inspeccionadas. Centro/emisor/captura/periodo, regla de cohorte, límites, originales y actuales, objetivos y pendientes, historia/evidencia/SHA-256 legibles, sin recortes ni solapamientos. Los archivos QA no se entregan como registros institucionales. Las 6 páginas de concordancia 1.15 también renderizadas e inspeccionadas, sin recortes ni solapamientos.

## Límites / siguiente fase

Falta registrar y revisar ejecución/no ejecución real, decisiones/comunicaciones, hitos/medidas y evaluación RTO/RPO, cierre/revisión autenticado; conciliación con activaciones reales, vencimientos originales y anteriores; validación de población/fuentes, configuración institucional y custodia. Ni plan firmado ni documento/cierre administrativo demuestran recuperación satisfactoria. No hay numerador/denominador validado ni I-11 oficial.
