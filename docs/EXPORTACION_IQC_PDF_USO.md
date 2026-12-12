# Exportación PDF de control interno de calidad (IQC)

Actualización: 29/10/2026. Tres modelos `QMS-IQC`, versión de consulta 1.0. Esta entrega adapta exportaciones y evita persistir recálculos visuales históricos; no valida el diseño clínico del IQC ni certifica conformidad ISO 15189.

## Acceso y selección

En **Control IQC**, `/iqc`, con lectura e impresión de **Quality**:

1. **PDF historial completo** descarga todos los resultados guardados, de todos los equipos/analitos/niveles. No aplica la selección de la gráfica. Orden por fecha guardada descendente e ID.
2. Seleccione equipo, analito y nivel. **PDF serie seleccionada** descarga la combinación exacta completa, por fecha ascendente e ID. Se comparan los tres textos, respetando mayúsculas y espacios; no se agrupan nombres parecidos como un mismo equipo. No hay filtro temporal ni límite de 500 filas.
3. **Resultado PDF**, en una fila del historial, descarga únicamente ese resultado, sin resultados vecinos o de otros niveles. Una selección inexistente o un resultado eliminado se rechaza expresamente.

Un historial/serie sin coincidencias se emite como selección vacía, sin acreditar que se hayan realizado los controles o que no hubiera incidencias. La consulta se realiza de nuevo: no exporta una copia antigua de la tabla ni ediciones sin guardar. Fechas iguales se ordenan por ID para reproducibilidad; esto no establece su secuencia real de adquisición.

## Qué contiene cada registro

Todos los campos funcionales de IQCResult: ID, equipo/analito/nivel como textos, fecha/hora, valor, media y DE diana guardadas, estado, regla Westgard y comentarios guardados. Los números conservan la representación de ida y vuelta del double, sin redondeo adicional; separador decimal invariante. Fechas de origen sin conversión o zona inferida; captura/emisión etiquetadas UTC.

Cada resultado conserva sus propias dianas. Si una serie contiene medias/DE distintas, el PDF lo advierte: no sustituye todo por la última diana ni supone que la serie pertenezca a un único lote o periodo validado.

El PDF no recalcula reglas, Z-score, CV, límites o nuevas estadísticas. Con DE cero/negativa/no finita no imprime un Z-score ficticio de cero ni certifica un estado conforme. Un estado o regla guardados desconocidos o incoherentes se conservan, sin convertirlos en OK, reparar la historia o emitir una liberación.

## Diferencia frente a la gráfica

La pantalla mantiene su algoritmo existente de visualización Westgard y Levey-Jennings. Puede mostrar un estado calculado distinto al persistido. Se avisa de esa diferencia en la página y en el PDF: el informe es una copia de los datos guardados, **no incluye la gráfica** ni convierte su recálculo visual en decisión registrada.

La carga de IQC se realiza ahora sin seguimiento EF. Así, recalcular la visualización o preparar el cálculo de un nuevo resultado no sobrescribe estados/reglas antiguos al guardar ese nuevo control. El resultado nuevo continúa usando el algoritmo previo de alta; no se cambia su criterio científico en esta entrega. La eliminación explícita recupera el registro de origen para evitar conflictos de instancia tras una carga sin seguimiento.

Se retiran los botones y la función de generación persistente de ejemplos: aquella función escribía controles y eliminaba registros con los textos de demostración. No se borra ni transforma ningún ejemplo o registro ya existente. Los simulacros de esta entrega se ejecutan exclusivamente en bases SQLite aisladas.

## Límites y pendientes clínicos del modelo

IQCResult no guarda unidad, ID de equipo/método/versión, lote/material de control, serie de dianas versionada, operador, revisor/fecha, decisión de liberación, acciones correctoras o documento de evidencia. Nivel es texto y no equivale a un lote identificado. No se inventan estos campos ni se consultan otros módulos para completarlos.

Los controles funcionales instrumentales del citómetro tienen registros propios en Equipamiento; estos PDF no los sustituyen. Tampoco contienen FCS, evaluación cualitativa/interpretativa de casos, compensación/unmixing o evidencia de revisión de gating. No acreditan por sí solos el IQC completo de un citómetro convencional o espectral.

Los registros borrados físicamente no se reconstruyen. El circuito heredado de alta/borrado y recálculo de pantalla no se convierte en este bloque en un circuito validado de revisión/cierre. Permanecen pendientes su evaluación funcional/científica, la trazabilidad estructurada y la política de enmiendas/retención, sin reparar retrospectivamente estados anteriores.

## Seguridad y auditoría de los PDF

El servidor resuelve roles actuales, permiso Quality de lectura/impresión y cuenta activa/no bloqueada al capturar y antes de entregar. Una pestaña antigua no conserva permisos revocados. No existe excepción nueva por el nombre del rol Director; se mantiene la excepción administrativa general del sistema.

Captura transaccional sin seguimiento EF. Emisor actual, ID de emisión, captura UTC, modelo y huella de instantánea se incluyen en el PDF. Antes de devolver bytes se registra `EXPORT_IQC_PDF` en auditoría HMAC, con ámbito/filtros/ID, captura y huellas de instantánea/PDF. Revocación/bloqueo o fallo de auditoría impiden la entrega. El emisor de la copia no se presenta como operador o revisor del control original.

Descarga directa desde memoria, sin crear un archivo persistente de exportación en el servidor. No es firma digital, copia cifrada o custodia inmutable. El laboratorio debe validar modelos, acceso/destino, retención y respaldo; no introducir identificadores de pacientes en los comentarios. La huella no sustituye una firma o una comprobación de integridad independiente del PDF descargado.
