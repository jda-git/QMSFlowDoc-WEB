# QA: corrección factual de originales de activaciones

30/10/2026. Seguimiento local 1.1; concordancia 1.19. Guía CORRECCION_ORIGINAL_ACTIVACIONES_USO.md. No aprobación institucional ni porcentaje I-11.

## Implementación y alcance

Operación específica ORIGINAL_CORRECTED, solo administrador con permisos actuales de Calidad/Documentos y contraseña, base activa/fuentes actuales, evidencia documental aprobada/en vigor y bytes verificados. Exige original distinto, fuente/error factual explícito (no prórroga), confirmación e impacto en cohortes/plazos/firmas/informes, comunicaciones/acciones. Se añade entrada ligada a base activa: original PRIMERO registrado y auditoría nunca se sobrescriben. Cambiar fecha ACTUAL, objetivos, alcance o responsable simultáneamente se rechaza; revisión ordinaria no introduce correcciones encubiertas.

Consulta actual muestra original primero/aplicable corregido y cohortes anterior/actual, aun retirado/reactivado o vuelto al primer valor por otra corrección acreditada. No desaparecen episodios ni se cambia fuente nativa/planes/indicadores. Recuperación usa la nueva base como cambio que exige cotejo y revisión nuevos: hechos/revisiones anteriores conservan fechas/objetivos/fallos fijados; firma histórica se compara con su original FIJADO, no se hace puntual retrospectivamente. No reconstruye cierres/cortes históricos. Corrección de originales de simulacros no implementada en esta fase.

PDF de ficha conserva historia completa, fuente/evidencia/impacto, firma real y ambas fechas/cohortes; los PDF previos no se modifican. Revalida permisos/fuente tras render y audita bytes exactos. Entrada/secuencia/cabecera/identidad original comprobadas contra auditoría HMAC, protección ORM y transacción. No impone doble firma ni acredita independencia: requiere validación/autorización institucional del procedimiento.

## Pruebas

93 dirigidas superadas (29 nuevas + 64 previas de seguimiento/recuperación), 0 fallos/omisiones, 1 min 3 s. Cobertura nueva: primer valor/filas/fuente nativa conservados; admin y prohibición de corrección encubierta; 13 casos inválidos o cambios combinados sin parcial; ausencia de base; retirada; fuente operativa/documental no actual; reprogramación/reactivación posteriores; segunda corrección de vuelta al primer valor; invalidación de recuperación y tardanza histórica no suavizada; firma/bytes fallidos; 3 manipulaciones SQL; concurrencia de firma/PDF en seguimiento y recuperación; PDF/bytes/privacy y HTML con ambas fechas. QA solo en memoria, sin correcciones ficticias en la base real.

PDF final de corrección: sus 4 páginas A4 renderizadas e inspeccionadas. Presenta primer original 20/10/2026 y corregido 20/11/2026, cohortes octubre/posterior, fecha actual conservada, firma real, motivo/error/impacto, bases previa/corregida y evidencia/huella. Sin recortes ni solapamientos. Concordancia final 1.19: sus 6 páginas también renderizadas e inspeccionadas, manteniendo límites/pendientes. Artefactos QA no son registros institucionales. Batería completa FINAL: 1820 superadas, 0 fallos/omisiones, 6 min 16 s (compliance-full.trx), incluidas las 29 nuevas. Compilación correcta; solo advertencias heredadas de plataforma/antiguas pruebas, ninguna nueva de este circuito.

## Datos y despliegue

No cambia esquema: nuevo valor de enumeración y campos dentro de JSON de entradas nuevas; no reserializa entradas antiguas ni cambia sus sellos HMAC. Modelo sin cambios pendientes. Copia SQLite consistente before-original-correction.db, SHA-256 B41996F8B4DBE731BF5FC7490276E89262568EE428A20A1B443E944831CF6D6D. Comparador de esquema completo y filas de negocio antes y DESPUÉS de arrancar: 134 tablas conservadas, quick_check=ok, foreign_key_check sin variación. Auditoría real previa/posterior válida: 127 eventos, 35 históricos recuperados, checkpoint 48b42eb0-77aa-4f5a-a407-ceb1ad61fbad. Sin mostrar/copiar/regenerar contenido de claves; clave y ancla conservan tamaños/fechas anteriores. Web reiniciada, lanzador PID 12996; HTTPS7130 login 200, followup/recovery 302 a login sin sesión. Sin errores de arranque; avisos heredados de EF/recuperación/certificado de desarrollo no confiable. No se cambió confianza del certificado. Compatibilidad de nuevas entradas: todas las instancias deben usar circuito 1.1 o posterior; no degradar solo binario tras registrar correcciones.

## Pendiente

Validación del procedimiento/roles/evidencias con operadores y su aprobación/custodia institucional, población completa y seguimiento conjunto por vencimiento original, anteriores/abiertos/vencidos, corrección formal de originales erróneos de simulacros y configuración antes de I-11. No se aprueban metas, cuadro 2.1 ni decisiones clínicas automáticamente.
