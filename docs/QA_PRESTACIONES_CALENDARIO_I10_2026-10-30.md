# QA técnica: prestaciones críticas y calendario planificado

Fecha: 30/10/2026. Módulo 1.0-calendario-prestaciones; concordancia 1.13.

## Implementación

- Ruta autorizada `/continuity/service-calendar`, desde Continuidad, sin entrada lateral nueva. Catálogo local explícito por prestación/código, no por equipo ni inferido de Cartera.
- Calendarios firmados con ámbito, referencia al maestro, vigencia/revisión, franjas semanales y excepciones civiles justificadas, responsable y evidencia fijada/contrastada por bytes. Revisiones de solo anexado, código único/inmutable e historia HMAC, cabecera ligada al último ID, retirada/reactivación administrativas sin revivir versiones antiguas.
- Consulta de 1-366 días civiles de Madrid, mes actual por defecto. Franjas positivas de hasta 24 horas, medianoche/24h explícitas, sin solapamientos/duplicados semanales, también en el cambio semanal. Recorte por rango/vigencia y sustracción de excepciones civiles de día completo antes de convertir a UTC.
- Duración por tiempo UTC transcurrido real. Extremos locales inválidos/ambiguos bloquean el total completo sin inventar una interpretación. Tramos resueltos parciales explícitamente advertidos; cero planificación no acredita ausencia ni disponibilidad.
- Proyección de la última declaración actual, no reconstrucción histórica. Fuentes/evidencia/revisión no actuales o retirada no producen total como vigente. Periodos abiertos y efecto futuro identificados.
- PDF de inventario o ficha/tramos/historia con permisos actuales Calidad/Documentos, nueva comprobación de auditoría y fuente tras render, auditoría de bytes exactos y sin exposición de errores técnicos al cliente.

No cambia Equipamiento, Métodos, Cartera, Contingencias o indicadores. No convierte avería/alarma en interrupción de prestación, no acredita alternativas efectivas y no calcula I-10 ni un denominador institucional validado.

## Validación

- Primer bloque específico: **54 correctas, 0 fallos/omitidas**, 19 s (`scratch/service-calendar-qa/calendar-targeted.trx`). Incluye conversiones Madrid, días DST de 23/25h, extremos ambiguos/inexistentes, turnos de medianoche, recortes/excepciones, solapamientos semanales, permisos, evidencia, firma, historia y PDF/HTML.
- Regresión completa definitiva: **1616 correctas, 0 fallos y 0 omitidas**, 5 min 12 s (`scratch/service-calendar-qa/compliance-full.trx`). Incluye las 54 específicas y toda la batería anterior. Sin cambios de código después de esa regresión.
- PDF finales renderizados con Poppler y revisados visualmente en TODAS sus páginas: calendario/ficha/tramos/historia 2 A4; retirada/historia 2 A4; concordancia 1.13 6 A4. Fechas, zona, horas Madrid/UTC, minutos, fuentes, historial y límites legibles, sin cortes/solapamientos. Artefactos SIMULACRO, no registros reales. La revisión visual de PDF se utilizó para verificar que planificación y disponibilidad no se confundan y que las unidades/fechas estén explícitas.
- Modelo EF sin cambios pendientes tras la migración. Compilación sin errores; solo advertencias históricas ajenas al cambio (DPAPI Windows, async sin await y nulabilidad/SQL de pruebas anteriores).

## Copia y migración

- Copia SQLite consistente `scratch/service-calendar-qa/before-service-calendar.db`, SHA-256 `F5498B12504DC5C3BF08CEF724DD85627BB4774176177531154AB991B7A3A005`. Artefacto técnico local excluido de Git; no sustituye respaldo cifrado/custodiado.
- Migración `20261030171034_AddServiceCalendars`: solo añade ServiceCalendarRecords/ServiceCalendarEntries, índices y relaciones restrictivas; no reconstruye tablas originales.
- Ensayo en clon: esquema y TODAS las filas de las 122 tablas originales conservados; 124 tablas resultantes, nuevas tablas vacías. quick_check correcto; foreign_key_check sin diferencias.
- Las pruebas usan bases aisladas y datos SIMULACRO; sin calendarios, prestaciones o decisiones reales fabricadas. No se modifican claves/anclajes.
- Migración aplicada y contraste final tras arranque: **124 tablas**, conservando esquema y todas las filas de las 122 originales; tablas nuevas vacías. quick_check correcto; foreign_key_check sin diferencias. Sin modificación de equipos/métodos/cartera/contingencias ni de datos de Personal.
- Auditoría válida: **127 eventos**, 35 históricos recuperados, checkpoint `48b42eb0-77aa-4f5a-a407-ceb1ad61fbad` conservado. Metadata de clave/anclaje intacta, sin regeneración ni salida de contenido.
- Solo se detuvo la instancia QMS verificada (2552, lanzador 1560) para compilar. Web actualizada arrancada en HTTPS 7130 (nuevo lanzador 19376); login HTTP 200 y ruta nueva HTTP 302 al login sin sesión, sin errores de arranque. No se alteró la confianza del certificado de desarrollo.

## Pendiente

Validar/cumplimentar inventario real y horarios/excepciones con el maestro, definir y registrar interrupciones/alternativas efectivas por prestación, unir solapamientos y contrastar calendario al corte, fuentes, reglas y custodia antes de diseñar/activar I-10.

Guía: `docs/PRESTACIONES_CALENDARIO_I10_USO.md`. Sin commit ni subida a GitHub en esta fase.
