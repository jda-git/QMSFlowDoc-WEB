# Verificación técnica: enmiendas de jornadas IQC

Fecha: 29/10/2026. Circuito 1.1-jornada-citometro; conciliación técnica 1.2. Entrega provisional, no aprobación institucional ni validación clínica de I-04.

## Cambios

- Rectificación factual de controles, intervalos y cancelaciones, referencias/programa, retirada lógica de hechos erróneos y reapertura para evidencia omitida.
- Editar + Aprobar en Calidad, lectura en Equipamiento y contraseña actual; retirada lógica solo por Administrador vigente. No se impone una segunda persona como requisito ISO inventado; la segregación local queda por validar.
- Originales y revisiones previas intactos. Toda enmienda/reapertura elimina la revisión de la representación vigente, no del historial; requiere una nueva revisión autenticada antes de sumar conformidad/excluir cancelación.
- Equipo, día e inicio original no se trasladan. Un error en esa identidad exige conciliación local, sin exclusión automática de denominador. No se retiran requisitos con controles vigentes, ni se convierte un tipo de hecho en otro.
- Tras una enmienda, nuevos hechos/revisiones se conservan como entradas versionadas. Se admiten incorporaciones históricas sin duplicar marcas y se exige gestión de recuperación frente a fallos omitidos. No habilita equipos ni liberación de resultados.
- Historial antes/después, fuente, actor, fecha y secuencia en pantalla/PDF; revisiones históricas no recalculadas al consultar. Guardas contra modificación/borrado y contra añadir nuevos hechos a los originales tras abrir historial.
- Huellas de estados e identidad no tratadas como autenticación por sí solas: se verifica la cadena HMAC y se cotejan todos los valores de cada entrada con su evidencia auditada. Sin clave o ante discrepancia se bloquea la operación, sin fallback desprotegido.

## Comprobaciones

- Compilación correcta de web y proyecto Compliance, sin errores; se mantienen advertencias previas (CS1998 de otros servicios, DPAPI Windows, nulabilidad y SQL de tests antiguos).
- **48 pruebas IQC correctas**, incluidas 20 nuevas sobre enmiendas: conservación, invalidación/revisión posterior, retirada administrador, cancelación/denominador, programa, faltantes, permisos actuales, contraseña/concurrencia, incorporación histórica, inmutabilidad, clave ausente y manipulaciones con huellas recalculadas o metadatos alterados. Formularios renderizados sin crear datos.
- **Batería completa: 1.166 correctas, 0 fallos, 0 omitidas**, duración 3 min 35 s. TRX: `scratch/iqc-amendments-qa/all-regression.trx`.
- Simulacros exclusivamente SQLite en memoria, sin jornadas/hechos/enmiendas QA en la base real. Los PDF de muestra son SIMULACRO, no registros de laboratorio.
- PDF de jornada y mes con originales e historial: siete páginas cada uno; matriz actualizada: cinco páginas. Las **19 páginas** renderizadas y revisadas visualmente, sin recorte/solapamiento. Textos extensos fluyen entre páginas con cabecera/pie comunes y trazabilidad de expediente. No se modificó el motor PDF común.
- Migración EF `20261029194545_AddIqcSessionRevisions`: una tabla aditiva; índices únicos de secuencia/antecesor, FK restrictivas, control de concurrencia. Sin cambios pendientes de modelo.
- Aplicación/reversión/reaplicación sobre copia y prueba transaccional de guarda: se rechaza retirada de tabla poblada; simulacro revertido. Datos originales, `quick_check` y claves externas comprobados.
- Copia consistente previa: `scratch/iqc-amendments-qa/before-iqc-amendments.db`; SHA-256 `30d27cb9262fe3839113d75deb3d734e00112a18d98f15c746c4bd10735c2e80`. Copias/PDF/logs de ensayo excluidos de Git.
- Base real migrada de **111 a 112 tablas**, únicamente nueva tabla vacía e historial de migración añadido. Todas las filas originales sin cambios. Auditoría válida: **124 eventos**, **35 históricos recuperados**, checkpoint original `48b42eb0-77aa-4f5a-a407-ceb1ad61fbad`. Clave y anclaje externos sin cambios.
- Web recompilada/reiniciada en `https://localhost:7130`; login 200 y jornadas sin sesión 302 al login. Persisten avisos conocidos de recuperación histórica documentada y certificado de desarrollo no confiable; no se cambió la confianza del certificado.

## Límites

No se ha probado aquí instalación productiva ni cliente de escritorio, ni se ha realizado una validación asistencial con operadores reales. La evidencia, calendario y actividad son declarados y requieren contraste; la aplicación no prueba que estén registradas todas las jornadas ni el universo de resultados del SIL. Validar configuración/programas/validez QC, rendimiento con el volumen local, uso de enmiendas y segregación, tratamiento de jornadas nocturnas/DST y custodia institucional definitiva antes de cerrar I-04. Los otros indicadores siguen según la matriz de brechas. Guía actualizada: `docs/IQC_JORNADAS_USO.md`.
