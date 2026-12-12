# Verificación técnica: jornadas IQC por citómetro

Fecha: 29/10/2026. Entrega provisional, no validación clínica ni aprobación institucional de I-04.

## Diseño confirmado

- El laboratorio confirma por mensaje que la unidad I-04 es una jornada de trabajo por citómetro.
- Nueva ruta `/iqc/sessions`, enlazada desde IQC, Indicadores y la concordancia. Sin entrada lateral duplicada.
- Programación original única equipo/día, requisitos QC explícitos, evidencias declaradas, intentos con fallo/recuperación conservados, intervalos de uso y revisión autenticada.
- Faltantes/no revisadas en denominador; futuras separadas; cancelación previa justificada sin QC/actividad solo excluida tras revisión; cero denominador no calculable. Conformidad solo tras revisión y cobertura QC de todos los intervalos declarados.
- Se exige QC estrictamente anterior al comienzo; marcas idénticas no prueban orden. La recuperación posterior no sanea uso previo. La revisión histórica conserva su resultado/versión, sin recalcularla al consultar.

## Resultados reproducidos

- Compilación de la web y proyecto de pruebas correcta; permanecen avisos ya existentes (DPAPI Windows, nulabilidad y SQL de pruebas antiguas; compilación inicial de infraestructura también mostró CS1998 previos).
- 28 casos específicos IQC: correctos; incluyen pantallas para lector/gestor, aritmética, cancelaciones/faltantes, límites temporales/validez, cambios de hora, fallo/recuperación/pausa, concurrencia, identidad, permisos vigentes, preservación y exportación/auditoría.
- Batería final completa del proyecto Compliance: **1.146 correctos, 0 fallos, 0 omitidos**, 3 min 27 s. Resultado `scratch/iqc-sessions-qa/all-regression-final.trx`.
- Los simulacros usan SQLite en memoria y entidades/evidencias SIMULACRO; no se insertan jornadas, controles o datos asistenciales QA en la base real.
- Migración `20261029181748_AddIqcScheduledSessions` generada con EF. Sin cambios pendientes de modelo. Aplicada/revertida/reaplicada en copia; la guarda rechaza retirada con contenido, mediante ensayo transaccional revertido. Comprobadas claves externas y `quick_check`.
- Copia consistente previa `scratch/iqc-sessions-qa/before-iqc-sessions.db`, SHA-256 `6f6f938b939876b530adf1e574042cc99401a90eb0703567995efd741896e7ff`.
- Migración real aditiva: 109 tablas previas a 111, solo se añaden jornadas/hechos vacíos y la entrada de historial de migración. Comparación de todas las filas originales sin cambios. 124 eventos de auditoría conservados.
- Verificador de auditoría: válido; 35 históricos originales recuperados, mismo checkpoint externo `48b42eb0-77aa-4f5a-a407-ceb1ad61fbad`. Clave y anclaje externos sin cambios.
- PDF de jornada y mes: tres páginas cada uno; matriz de concordancia actualizada: cinco páginas. Renderizados y revisados visualmente. Hechos en orden de ocurrencia y bloques cortos mantenidos juntos; no se modifica el motor común para esta entrega. Exportación exige permisos de imprimir en Calidad/Equipamiento y escritura de hashes en auditoría HMAC antes de devolver bytes; permisos revalidados tras renderizar.
- Web recompilada/reiniciada en `https://localhost:7130`. Login 200; jornadas y concordancia sin sesión 302 al login. Continúa el aviso conocido del certificado de desarrollo no confiable; no se cambió su confianza.

## Límites y siguiente trabajo

No se ha validado la solución de escritorio ni un despliegue productivo. La prueba visual PDF y las pruebas de componente no equivalen a una validación asistencial con operadores/instrumentos reales. La programación/evidencia/actividad son declaradas y no se cotejan automáticamente con fabricante/SIL/FCS; no habilitan equipos ni resultados. El conjunto local no acredita todos los días del laboratorio.

Antes del uso definitivo: circuito de enmiendas trazables (ahora no se editan/borran originales), cobertura de calendario y programa de QC por citómetro, criterios/validez e intervalos asistenciales, configuración institucional aprobada y custodia definitiva. Deben validarse además jornadas nocturnas y tratamiento con desplazamiento explícito de horas ambiguas; actualmente las marcas DST ambiguas/inexistentes se rechazan, sin inventar su orden. El resto de los indicadores continúa según la matriz de brechas; no se declara completado I-04 institucional ni los doce indicadores.
