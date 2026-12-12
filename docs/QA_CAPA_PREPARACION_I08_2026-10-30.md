# QA técnica: preparación documental de I-08

Fecha: 30/10/2026. Preparación 1.0-preparacion-I08; concordancia 1.11.

## Entrega

- Ruta autenticada `/quality/capa-preparation`, desde Seguimiento CAPA, sin nueva entrada lateral. Periodo configurable, trimestre actual por defecto, archivo solo para administrador.
- Consulta conjunta y coherente en una transacción de controles CAPA e historial autenticado de revisión del inventario. La lectura pública de inventario conserva la revalidación posterior de cuenta/autoridad.
- Todas las filas visibles en grupos de objetivo original: anteriores, del periodo, posteriores y sin original. Sin recortes, sin imputar el DueDate ni las prórrogas al original, y sin excluir automáticamente canceladas/archivadas.
- Original, operativo, DueDate heredado, alta del plan UTC, implantación/verificación declaradas y fechas de registro UTC separados. Comparaciones inclusivas con la fecha original que no declaran cierre; valores ausentes no se transforman en éxito/cero.
- Avisos de plan/original, implantación y verificación registrados después del objetivo, comparando día civil de Madrid; no se presentan como prueba de estado histórico contemporáneo. Se conserva el resultado más reciente, sin elegir una verificación anterior conveniente.
- Conciliación actual, resultado, recurrencias pendientes y archivo visibles. Documentación favorable actual no equivale a cierre en plazo. CompletedAt es implantación, no cierre CAPA; el cierre de NC no se atribuye a cada acción.
- Revisión de inventario del mismo periodo/ámbito: brechas, ausencia, retirada, cambio de fuente o declaración local coincidente se distinguen sin convertirlas en validación institucional. La referencia a evidencia fijada no recertifica la vigencia actual del archivo.
- Cuatro recuentos de filas locales, no numerador/denominador oficiales. Sin porcentaje, metas, activación de indicador ni escrituras de negocio. Cero filas y periodos aún abiertos llevan avisos explícitos.
- PDF nativo con componentes por fila, inventario, centro/emisor/captura, ámbito, límites, grupos y huellas. Antes de entregar, se revalidan roles actuales/archivo, historiales HMAC y la huella de todo el contenido de la consulta; auditoría de los bytes exactos. Cambios de fuentes/revisiones o fallo de firma impiden entregar.

## Validación

- Compilación web correcta. Primer bloque específico correcto: 83 pruebas, 0 fallos/omitidas, 36 s, `scratch/capa-preparation-qa/preparation-targeted.trx`; incluye las 55 de revisión del inventario.
- Tras ese bloque se añadió la visualización del alta del plan y dos pruebas del límite de día local de Madrid.
- Regresión completa definitiva: **1500 correctas, 0 fallos y 0 omitidas**, 10 min 38 s, `scratch/capa-preparation-qa/compliance-final.trx`. Incluye **30 pruebas específicas de preparación I-08**, además de las 55 de revisión de inventario y todas las anteriores.
- Casos cubiertos: fechas heredadas/no estructuradas, objetivo original frente a prórroga, fechas declaradas frente a alta tardía, verificación no eficaz/no concluyente, conciliación y recurrencias actuales, revisión de inventario coincidente/desactualizada/retirada y ámbito diferente, los cuatro grupos, archivo/cancelación sin exclusión automática, roles vigentes/cuenta/bloqueo, periodos inválidos, coherencia de fuentes, revocación/cambios de fuente o revisión durante render, firma fallida, alteración SQL, fecha civil de Madrid, HTML y autorización de ruta.
- PDF definitivos renderizados con Poppler y revisados visualmente en todas las páginas: preparación 5 A4, concordancia 1.11 6 A4. Legibles, sin cortes ni solapamientos, con límites, fechas, altas tardías, estado de inventario y grupos separados. Se verificaron también los títulos extraídos de los cuatro grupos. Artefactos SIMULACRO, no registros reales.
- La revisión visual de PDF guio la comprobación de separación entre hechos declarados, registro y límites institucionales. Se conserva el generador PDF nativo.
- No hay cambios de modelo/esquema ni migración en esta fase.
- Modelo EF comprobado sin cambios pendientes. Compilación sin errores; se conservan las advertencias históricas ajenas a esta fase de DPAPI Windows y nulabilidad/SQL en pruebas anteriores.

## Base real y custodia

- Copia SQLite consistente previa: `scratch/capa-preparation-qa/before-preparation.db`, SHA-256 `3C253A332EB9B0EF082ECF88887F693D88018478999454DB18F425289DA913B7`. Artefactos técnicos excluidos de Git; no sustituyen la copia cifrada/custodiada.
- Comparación inicial: esquema y filas originales conservados, 120 tablas, revisiones de inventario 0 registros / 0 entradas. quick_check correcto; foreign_key_check sin diferencias.
- Las pruebas usan bases aisladas y datos SIMULACRO; no crean fechas, declaraciones, aprobaciones o indicadores reales. No se modifican claves/anclajes externos.
- Al comenzar la validación no había instancia QMS activa en el puerto 7130; no fue necesario detener otros procesos.
- Tras arrancar, comparación final de esquema y TODAS las filas originales correcta: 120 tablas, revisión de inventario 0 registros / 0 entradas. Sin datos de simulacro ni cambios de negocio. quick_check correcto y foreign_key_check sin diferencias.
- Auditoría válida: 126 eventos, 35 históricos recuperados, checkpoint `48b42eb0-77aa-4f5a-a407-ceb1ad61fbad`. Metadata de clave/anclaje intacta, sin leerla a la salida ni regenerarla.
- Web actualizada arrancada en HTTPS 7130 (lanzador 15204). Login HTTP 200; nueva ruta HTTP 302 al login sin sesión. Sin errores de arranque; permanece el aviso conocido del certificado de desarrollo no confiado y no se ha modificado su confianza.

## Pendiente institucional

Definir/validar con el laboratorio qué hecho/documento acredita el cierre CAPA y su fecha histórica, completar originales/casos heredados y población real, cotejar evidencia contemporánea y recurrencias y aprobar configuración/custodia. No se deduce el cierre de CompletedAt, de VERIFIED solo o de una NC cerrada. Solo después corresponde diseñar/validar el cálculo institucional.

Guía: `docs/CAPA_PREPARACION_I08_USO.md`. Sin commit ni subida en esta fase.
