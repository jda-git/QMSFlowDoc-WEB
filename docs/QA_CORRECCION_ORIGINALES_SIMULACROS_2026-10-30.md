# QA: corrección de originales de simulacros

30/10/2026. Programación 1.1; concordancia 1.20. Guía CORRECCION_ORIGINALES_SIMULACROS_USO.md. No aprobación institucional ni porcentaje I-11.

## Alcance

ORIGINALS_CORRECTED en /continuity/drills: admin, permisos actuales Calidad/Documentos, contraseña actual, plan activo/fuente actual, evidencia aprobada/en vigor y bytes verificados. Corrige una o ambas fechas originales, distintas de las aplicables y orden coherente ejecución/revisión. Fuente histórica, error factual confirmado (no prórroga), impacto/cohortes/puntualidad/firmas/PDF y comunicaciones/acciones. No cambia código/nombre, fechas actuales, objetivos/alcance/criterios/seguridad/responsable. Nueva entrada ligada al plan anterior; identidad y primeros originales no se sobrescriben, ni firma/PDF/cohorte histórica. Revisiones ordinarias no introducen correcciones encubiertas. Retirada/reactivación y otra corrección, incluso vuelta al primer valor, conservan historia.

Evaluación y seguimiento conjunto reconocen corrección como nuevo plan que requiere cotejo de hechos/revisión, sin modificar los anteriores ni revivir revisión. Firma tardía contra vencimiento FIJADO y comienzo posterior al día de ejecución ORIGINAL FIJADO se mantienen aunque el original actual se mueva después. Comparación de días Madrid, no hora planificada/éxito global/I-11. Ausencia de inicio no infiere ejecución ni puntualidad. RTO/RPO desfavorables conservados. No crea/cambia episodios reales, equipos o indicadores. Autoridad/independencia y aprobación del procedimiento siguen siendo institucionales, no se impone doble firma ni se certifica ISO.

## Pruebas

104 dirigidas superadas (37 nuevas + previas de planificación/evaluación), 0 fallos/omisiones, 1 min 8 s. Nuevas: 3 variantes de corrección de una/ambas fechas sin sobrescribir raíz/entrada/fuente; admin y corrección encubierta; 19 inválidos/cambios combinados sin parcial; no alta/reactivación por corregir; contraseña/fuente/bytes; fallo de firma; reprogramación/retirada/reactivación y corrección de vuelta; plan fijado/firmas/demora y fallo RPO preservados y revalidación; 4 ataques SQL/ORM; firma concurrente; cambios durante render de 3 tipos PDF (plan/evaluación/conjunto); contenido PDF/bytes auditados y HTML con primeros/corregidos. QA en memoria: sin simulacros, resultados o correcciones ficticias en base real.

Compilación completa no incremental: 0 errores, 14 advertencias heredadas de DPAPI/plataforma/async/antiguas pruebas; ninguna propia de este circuito. Batería completa FINAL: 1857 superadas, 0 fallos/omisiones, 7 min 18 s (compliance-full.trx), incluidas las 37 nuevas. Modelo sin cambios pendientes.

PDF finales de planificación y evaluación de originales corregidos: 4 A4 cada uno, todos renderizados e inspeccionados. Plan conserva primero 09/10 y 20/10 frente a corregidos 10/11 y 20/11, fechas actuales intactas, cohortes, historia/vínculo, fuente/evidencia e impacto. Evaluación conserva plan fijado con inicio tardío y firma posterior al original, revisión no actual y RPO 10 frente a objetivo cero desfavorable. Concordancia final 1.20: 7 A4 también renderizados e inspeccionados; límites y pendientes se conservan. Sin recortes/solapamientos ni contraseñas. Artefactos QA no son registros institucionales.

## Datos y despliegue

No migra tablas: nuevo tipo de entrada/campos JSON, sin reserializar anteriores ni cambiar sus sellos. Copia SQLite consistente before-drill-original-correction.db SHA-256 D38362DEE4042AF61CC98250F75598D8F0E965E19FEB6B7504545436021A32A4. Esquema/filas de negocio antes y DESPUÉS de arrancar: 134 tablas conservadas, quick_check=ok, foreign_key_check sin variación; modelo sin pendientes. Auditoría previa/posterior válida: 127 eventos, 35 históricos recuperados, checkpoint 48b42eb0-77aa-4f5a-a407-ceb1ad61fbad. No se muestran/copían/regeneran claves; metadatos de clave y ancla conservados. Web reiniciada con lanzador PID 16108, HTTPS7130 login 200, drills/evaluations 302 a login sin sesión. Sin errores de arranque, avisos heredados de EF/recuperación/certificado de desarrollo no confiable; confianza del certificado sin cambiar.

## Pendiente

Cumplimentación/validación real de fuentes/objetivos/evidencias y procedimientos de corrección/autorización, población completa, conciliación conjunta por original y anteriores/abiertos/vencidos, configuración y custodia antes de porcentaje/metas I-11. Código de identidad erróneo no se cambia aquí: requiere conciliación sin duplicar población. Tras registrar correcciones todas las instancias deben usar programación 1.1 o posterior, no degradar solo binario. Cuadro 2.1 sigue como especificación en borrador.
