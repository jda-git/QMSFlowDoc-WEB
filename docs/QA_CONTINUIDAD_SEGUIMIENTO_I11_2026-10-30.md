# QA de seguimiento conjunto de continuidad

30/10/2026. Versión técnica 1.0; concordancia 1.17. No aprobación institucional ni indicador I-11 completo.

## Circuito y controles

Ruta autenticada /continuity/followup, botón desde Continuidad. Tipos ACTIVACIÓN/SIMULACRO conservados. Base de original de revisión/cierre de activación con evidencia, fuente histórica, fecha actual, reprogramación, objetivos RTO/RPO y firma. Sin original se conserva brecha, no se imputa desde NextReviewAt/alta/cierre. Canceladas/retiradas, anteriores/posteriores y planes sin hechos permanecen visibles. La fuente nativa solo aporta número/ID/revisión/estado/fechas/conteos y huella de metadatos hijos; no selecciona causas, comunicaciones, contenido o referencias clínicas. No modifica episodios/estudios/procesamiento/planes/indicadores.

Permisos actuales Calidad+Documentos, firma con contraseña y verificación de bytes documentales. Original/identidad/entradas protegidos por ORM; contenido/secuencia/cabecera contrastados con auditoría HMAC. Retirada/reactivación solo admin, sin revival ni exclusión automática. Fuente distinta o evidencia cambiada marca cotejo, no reinterpreta historia. Exportaciones revalidan permisos/fuentes después de render y auditan bytes exactos. No se calcula rendimiento de activaciones ni porcentaje I-11; cierre nativo/documental no acredita recuperación satisfactoria.

## Pruebas

27 nuevas dirigidas superadas en 20 s: tres estados nativos sin inferir original; preservación de fuente/estado/plazo nativo; cohortes/reprogramación y original inmutable; datos/fechas/objetivos/evidencia inválidos sin parcial; cambio de conciliación y firma desactualizada; retirada/reactivación admin; manipulación ORM/SQL/cabecera; fallo de firma; bytes/metadatos cambiados; anonimato/contraseña/permisos; revocación de impresión y cambio de fuente durante render; PDF de tipos/faltantes/fallos/bytes auditados sin contenido clínico; HTML/ruta autenticada. Simulacros y episodios QA en memoria, sin decisiones ficticias en base real. Batería completa FINAL: 1754 superadas, 0 fallos, 0 omisiones, 5 min 55 s; compliance-full.trx. Compilación correcta con advertencias heredadas, sin nuevas propias del módulo.

## Migración y conservación

Copia consistente before-followup.db, SHA-256 4D5B543EFC5F913957D054681B8F8EE8215BBA0F722F73C710F1142624635AE8. Sin copiar claves. Migración 20261030193821_AddContingencyFollowup: solo ContingencyFollowupRecords/Entries con FK restrictivas e índices únicos. Clon y base REAL: 130 tablas previas conservadas (esquema y filas), 132 actuales, nuevas vacías; quick_check=ok y foreign_key_check sin variación. Conservación repetida tras arranque, correcta. Modelo sin cambios pendientes. Auditoría real válida antes/después: 127 eventos, 35 históricos recuperados, recuperación 48b42eb0-77aa-4f5a-a407-ceb1ad61fbad. Clave/ancla con metadatos conservados. Lanzador web PID 14100, HTTPS7130: login 200, seguimiento/evaluación 302 a login sin sesión. Sin errores de arranque; avisos heredados de filtros EF/recuperación/certificado de desarrollo, sin cambiar confianza del certificado.

## Revisión visual

PDF conjunto: 3 A4, con activación sin original y simulacro revisado con RPO desfavorable, fuentes tipadas y referencia al expediente completo del simulacro. Ficha de base: 3 A4 con original/actual, objetivos no medidos, pendientes nativos e historia firmada. Todas las páginas finales renderizadas e inspeccionadas, sin recortes ni solapamientos, al igual que las 6 páginas finales de concordancia 1.17. Límites y pendientes conservados. QA no se entrega como registro institucional.

## Pendiente

Cumplimentación y validación de originales/fuentes/objetivos históricos/población, procedimiento formal de corrección de originales factualmente erróneos sin sobrescritura, medidas/evaluación revisada de activaciones reales y conciliación institucional del conjunto. La pantalla local no demuestra integridad clínica, recuperación, revisión I-11, configuración aprobada ni custodia definitiva.
