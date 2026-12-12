# QA técnica: ejecución y eficacia documental CAPA

Fecha: 30/10/2026. Servicio 1.1-ejecucion-eficacia; concordancia técnica 1.7. Ampliación de la fuente de I-08, no cálculo del indicador ni cierre de la NC/CAPA primaria.

## Alcance entregado

- Se amplía el mismo control `/quality/capa-plans`, sin duplicar la CAPA ni añadir otro menú lateral. Enlaces desde No Conformidades y desde la acción individual.
- Implantación REAL con fecha, ejecutor identificado, actuaciones, seguimiento y evidencia documental aprobada. Fecha entre el plan y hoy. Una única implantación activa; no se copia CompletedAt ni se prorroga un hito ya ejecutado.
- Cada verificación conserva inicio/fin de observación, fecha real, resultado explícito, recurrencia declarada, hallazgos frente a criterios, impacto, medidas y seguimiento. Requiere implantación estructurada y verificador distinto del ejecutor real, incluso siendo administrador.
- Sin resultado preseleccionado. Eficaz no es compatible con recurrencia observada o no valorada. No eficaz/no concluyente permanece pendiente; puede haber revisión posterior documentada, sin eliminar el primer intento ni retrofechar la nueva verificación antes de la anterior activa.
- Se mantienen fecha original y prórrogas, autenticación de historia HMAC, permisos actuales, contraseña y evidencia actual/aprobada/en vigor con comprobación de bytes al registrar. Las retiradas administrativas por error siguen el orden inverso de dependencias, sin borrar entradas.
- Las cuentas del sistema, incluidas las inactivas solo para referencia histórica, identifican al ejecutor. Se fija nombre/ID en la entrada; un cambio posterior de nombre no reescribe los hechos. Esto no concede permisos ni acredita por sí solo que se eligiera correctamente al ejecutor: corresponde contrastarlo con evidencia y procedimiento institucional.
- El PDF incluye plan, fechas originales/operativas, implantación y última verificación activas, más todos los intentos y retiradas. Emisor/captura y huellas; auditoría de los bytes finales antes de entregar.

## Pruebas y simulacro

- Compilación Web/Compliance correcta. Advertencias previas de DPAPI, nulabilidad y SQL de pruebas históricas, sin errores finales.
- Batería completa: **1.348 correctas, 0 fallos, 0 omitidas**, 6 min. Resultado `scratch/capa-effectiveness-qa/execution-all-regression.trx`.
- **69 casos CAPA correctos**, de los que 34 son nuevos en esta fase. Incluyen cronología, identidad, independencia administrativa, resultados desfavorables, recurrencia, reevaluación, conservación de originales y fuente, contraseña, evidencia, concurrencia, auditoría, retirada e integridad de la exportación.
- Compatibilidad autenticada: se crea un original con JSON del esquema anterior, sin ningún campo nuevo, y su auditoría HMAC. Se consulta y amplía con implantación/verificación, comprobando que el JSON original y sus fuentes no se reescriben.
- Manipulación SQL de un resultado No eficaz a Eficaz detectada; lectura y exportación bloqueadas. Fallo de auditoría/evidencia no deja verificación parcial.
- Simulacro aislado: objetivo original 31/07, implantación 20/07, observación 21/07-20/08, primera revisión 21/08 No concluyente y posterior 22/08 Eficaz. Revisor distinto del ejecutor. Ambas revisiones y el original permanecen. La ficha primaria no cambia, no se genera porcentaje I-08.
- QA visual mediante renderizado de todas las páginas finales: control con ejecución/verificaciones 4 páginas A4; control de plan/prórroga sin ejecución 2 páginas; concordancia 1.7, 6 páginas. Sin cortes, solapamientos ni caracteres ilegibles. Todos son artefactos SIMULACRO, no registros del laboratorio.

## Base real y arranque

- Copia SQLite consistente previa: `scratch/capa-effectiveness-qa/before-execution.db`, SHA-256 `25797E9657585DF057E569D2C15FC8B9681EBC38AD3B0598B9D2AB7946BC7AAB`. Es copia local de validación; no sustituye copia cifrada y custodiada.
- Sin migración nueva: solo se amplían tipos de evento y campos opcionales del JSON. Valores originales del enum explícitos y preservados; no cambia el formato de autenticación de entradas ya registradas. No implica que una versión antigua del programa pueda interpretar eventos nuevos.
- EF confirma modelo sin cambios pendientes. Comparación de todas las filas y del esquema real contra la copia: conservados, 118 tablas, registros/entradas de control CAPA vacíos. quick_check correcto; foreign_key_check sin diferencias. Sin decisiones ficticias en la base real.
- Auditoría válida: 126 eventos, 35 históricos recuperados y checkpoint `48b42eb0-77aa-4f5a-a407-ceb1ad61fbad` conservado. Sin regenerar claves ni modificar anclaje externo.
- Web recompilada y reiniciada en HTTPS 7130. Login HTTP 200; ruta del control HTTP 302 al login sin sesión. Sin errores de arranque. Permanecen los avisos conocidos del certificado de desarrollo no confiado y de recuperación histórica documentada; no se ha modificado la confianza del certificado.

## Límites y siguiente fase

No se sincronizan estados, CompletedAt, texto de eficacia, vencimientos ni alertas de la ficha primaria. Sus botones antiguos no generan estas entradas estructuradas. Se señala una discrepancia VERIFIED sin eficacia activa favorable, pero no se reabre ni corrige automáticamente la fuente. La cronología/periodo declarado necesita validación humana contra el plan; no se interpreta su texto como una regla automática.

Pendientes: conciliación controlada con ejecución/cierre primarios, recurrencias entre expedientes, población completa/vencidas anteriores, custodia y validación institucional antes del cálculo I-08. Un registro documental favorable no certifica por sí solo conformidad ISO ni validez asistencial.

Guía actualizada: `docs/CAPA_PLAZOS_PLAN_USO.md`. Sin commit ni publicación a GitHub en esta fase.
