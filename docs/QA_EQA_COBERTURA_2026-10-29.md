# QA técnica: expedientes de cobertura externa por método

Fecha: 29/10/2026. Servicio 1.0-cobertura-revisada; concordancia técnica 1.4. No es validación asistencial, aceptación institucional ni cierre completo de I-05.

## Entrega

- Ruta autenticada /eqa/coverage; enlaces desde EQA y el inventario B de I-05. Un solo elemento lateral EQA activo.
- Clasificación explícita por método, sin requisitos ni aprobaciones importados. Vía EQA, alternativa o brecha; justificación, alcance, frecuencia/plan, participación/ejecución, criterios, evaluación, versión de evidencia e intervalo de vigencia/revisión.
- Historial de entradas inmutables. Cada guardado conserva el borrador; aprobar no reescribe anteriores. La retirada administrativa conserva fuentes y no reactiva una aprobación previa.
- Evidencia del Gestor Documental fijada a una versión aprobada y vigente; bytes contrastados al aprobar. Métodos, programas, mappings e inscripciones comprobados sin inferir suficiencia técnica automáticamente. La consulta posterior verifica metadatos, no todos los bytes externos continuamente.
- Permisos actuales, bloqueo/inactividad, contraseña para aprobación/retirada, control de concurrencia y revalidación antes de entregar PDF. Identidad e historial contrastados con auditoría HMAC, no protegidos solo por hashes sin clave.
- Proporción local condicionada a clasificación vigente de todos los métodos ACTIVE; estados desconocidos bloquean cálculo. Históricos conservados/exportables fuera del denominador. Sin objetivos, CAPA, aprobación institucional ni liberación clínica automáticos.

## Verificación

- Proyecto Web y Compliance compilados. Advertencias previas de DPAPI/plataforma, nulabilidad y tests SQL antiguos, sin nuevos errores.
- Batería final: **1.238 correctas, 0 fallos, 0 omitidas**, 3 min 38 s. Archivo scratch/eqa-coverage-qa/coverage-final-regression.trx.
- Incluye 40 casos específicos de cobertura y caso de menú. Simulacros SQLite en memoria: borradores, aprobaciones, sustitución, retirada administrativa/rol falsificado, fechas futuras/vencidas, cero denominador, no requeridos, brechas, estados desconocidos, permisos revocados, cuentas bloqueadas/inactivas, evidencia alterada, cambios de método/documento/alcance, inscripción, manipulación SQL e identidad del expediente, fallo de auditoría, impresión y render HTML.
- Se corrigieron un marcado EF incorrecto de nuevas entradas sobre expediente existente, una aserción HTML que no decodificaba entidades y el texto de concordancia. La batería final se ejecutó después de las correcciones.
- PDF final de expediente: tres páginas A4; concordancia 1.4: seis páginas. Nueve páginas renderizadas y revisadas visualmente. Etiquetas en castellano, fechas, emisor, método, estado, datos, fuentes fijadas, identificadores, huellas y entradas completas. Sin credenciales, pacientes ni rutas de almacenamiento. Comprobaciones adicionales de exportación y huella correctas.
- Autorización por atributo en ruta y pruebas de cuerpo HTML; comprobación HTTP: login 200; /eqa/coverage sin sesión 302 al login. No sustituye prueba de aceptación con usuarios e instrumentos reales.

## Migración y conservación

Migración 20261029204646_AddEqaCoverageAssessments. Se revisó el código y se probó sobre copia consistente antes de aplicarla. Añade únicamente EqaCoverageRecords y EqaCoverageEntries con índices de identidad/secuencia, concurrencia y restricciones de relación. Sin cambios de modelo pendientes.

Copia previa: scratch/eqa-coverage-qa/before-coverage.db; SHA-256 369711b5cc34537c6195bb615657b07a70ed6c80693ddbf46e7c4f11caff4a0e. Material de simulacro en scratch, no son registros reales.

Después de aplicar y reiniciar: 114 tablas, ambas tablas nuevas vacías. Filas originales preservadas, salvo adición de la fila de migración y de un evento LOGIN_SUCCESS legítimo al usar la web. Comparación de auditoría permite solo anexos y comprueba que todos los eventos/enlaces originales siguen idénticos. quick_check correcto y estado de claves externas sin cambios.

Auditoría final válida: 125 eventos, 35 históricos recuperados, checkpoint 48b42eb0-77aa-4f5a-a407-ceb1ad61fbad conservado. Esta entrega no modifica la clave ni el anclaje externos; sus fechas de modificación siguen siendo anteriores al trabajo (24/07/2026 y 27/10/2026). Persisten avisos conocidos de certificado de desarrollo no confiable y recuperación histórica documentada; no se cambió la confianza del certificado.

## Pendiente de aceptación

Cumplimentar y revisar expedientes reales con el laboratorio, validar completitud de cartera, alcances, criterios, evidencia de participación/alternativas, permisos y custodia. Completar por separado A de I-05 con evaluabilidad, no participación, causas y exclusiones documentadas, y aprobar la configuración institucional. La existencia de esta pantalla y una proporción local no acreditan cumplimiento ISO.
