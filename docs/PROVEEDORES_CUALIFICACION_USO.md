# Cualificación y seguimiento de proveedores por alcance

Acceso directo: **Mejora Continua → Proveedores**, ruta `/improvement/suppliers`. La web tiene un único formulario de evaluación por alcance. Se han retirado el formulario, la consulta y la exportación del circuito antiguo de puntuaciones. Se conserva su tabla para la compatibilidad de importación de bases antiguas; las puntuaciones no se convierten en cualificaciones.

## 1. Qué representa

El maestro de entidades sigue siendo el de Inventario. No se crea otro catálogo de empresas. El nuevo listado REG-CIT-GEN-007-01 presenta el estado por producto/servicio y enlaza cada alcance con sus evaluaciones REG-CIT-GEN-007-02. ANX-CIT-011 no se convierte en una segunda lista nominal.

La implementación toma como referencia el contenido del PNT GEN-007 v2.1 adjunto, que figura como borrador pendiente de aprobación. El laboratorio debe aprobar su procedimiento, criterios, modelos y circuito antes de declarar equivalencia operativa. La actualización del software no aprueba el PNT ni certifica conformidad ISO.

Se admiten cualificación inicial, revisión retrospectiva con evidencia histórica, evaluación periódica y reevaluación extraordinaria por cambios/incidencias. La fecha histórica de actividad se distingue de la fecha real de confirmación en QMS. Nunca se genera una aprobación previa ficticia.

## 2. Permisos y datos restringidos

La nueva sección de permisos es `SupplierQualifications`, visible en Configuración como Proveedores/cualificación por alcance. Por defecto solo Administración, Calidad y Dirección pueden consultar, imprimir, crear, editar preparaciones y confirmar decisiones. No se concede borrado. La consulta abarca todos los expedientes de la sección: no existe aislamiento individual por proveedor.

Las decisiones requieren permisos actuales, cuenta y perfil de Personal activos y contraseña vigente. Los nombres y cuentas de quien registra las decisiones proceden del servidor. Un responsable de acciones debe corresponder a un perfil/cuenta activo.

No introduzca pacientes, contenido clínico, contratos completos ni detalles sensibles de conflictos en los textos. Consigne referencias recuperables a los módulos RIES/REA/EQ/INF, a Imparcialidad o al dossier corporativo restringido. Compartir permisos de esta sección puede revelar metadatos de contratos o custodios.

## 3. Alta de proveedor y alcance

1. Cree o compruebe la entidad en **Inventario → Proveedores**, con su nombre y contacto. El NIF/CIF y demás datos contractuales pueden quedar referenciados en el expediente corporativo cuando no tengan campo propio en QMS.
2. Pulse **Evaluar** en la fila del proveedor o **Nueva evaluación** en la parte superior. Si hay un borrador, **Abrir borrador** lleva a esa preparación.
3. Seleccione proveedor y código estable del alcance, por ejemplo `MANT-CITOMETRO-A` o `AC-CD19-PANEL-B`. El mismo proveedor y código identifican revisiones del mismo expediente. Un alcance distinto requiere código distinto.
4. Delimite producto/servicio, área, familia, finalidad de evaluación y criticidad A/B/C con justificación. A es crítico; B, importante; C, general. El sistema exige que una entidad tipificada como laboratorio de derivación utilice la familia de laboratorio/consultor.
5. Registre fecha real de evaluación, periodo y fuentes revisadas. Una revisión retrospectiva debe explicitar qué evidencias históricas se han comprobado.

No use un código nuevo para ocultar un alcance rechazado. La correspondencia semántica entre códigos, referencias y usos requiere control del custodio: QMS no detecta automáticamente que dos descripciones representan el mismo servicio.

## 4. Requisitos y criterios cualitativos

Defina requisitos concretos, comunicación al proveedor o contratación, acuerdos/responsabilidades/confidencialidad, alternativas y dependencia técnica, contingencia, incidencias/riesgos/acciones y revisión de imparcialidad.

En reactivos, identifique lo aplicable a clon, fluorocromo, referencia, CE-IVD/RUO, IFU, estabilidad, almacenamiento/transporte y compatibilidad del panel. En equipos/intervenciones, incluya informes, trazabilidad, mantenimiento y verificación/liberación posterior. En calibraciones, certificados, identificación, resultados e incertidumbre cuando proceda. En software/FCS, incluya versiones, cambios, acceso remoto, usuarios, intervenciones, seguridad, respaldo y recuperación.

Cada criterio contiene requisito definido, resultado y evidencia/conclusión o justificación de no aplicación. Hay nueve bloques esenciales: adecuación técnica; estado regulatorio; documentación/trazabilidad; confidencialidad; seguridad; aceptación/validación local requerida; competencia/acreditación; acuerdos/responsabilidades; continuidad. Se añade desempeño de calidad, plazos/disponibilidad, soporte, comunicación y coste/eficiencia/sostenibilidad.

Resultados posibles: pendiente, conforme, no conforme o no aplica justificado. La adecuación técnica no admite no aplicación. Para software/datos y derivaciones hay bloques adicionales que exigen conformidad expresa, sin dispensa por no aplicación.

**No se calcula una media.** Cualquier requisito esencial no conforme o cualquier evidencia pendiente bloquean una decisión de aprobación, incluso condicionada. El proveedor único, buen precio, puntualidad o exclusividad no compensan un requisito esencial. Una aprobación sin condiciones tampoco se permite si hay otros criterios no conformes.

Estos controles validan datos declarados, no la veracidad técnica o jurídica de una evidencia. La clasificación correcta, aplicabilidad y suficiencia de los requisitos corresponden a las autoridades competentes.

## 5. Laboratorios de referencia y consultores

Use criticidad A y detalle actividad, muestra/matriz y competencia. Registre acuerdo de responsabilidades, transporte/muestras, TAT, críticos, informes/rectificaciones, confidencialidad y contingencia. PRE-004 sigue siendo el registro de cada derivación; no se duplican pacientes ni envíos aquí.

Si la actividad contratada pertenece al alcance acreditado, registre organismo/reconocimiento aplicable, fuente oficial, alcance específico y matriz, y fecha real de comprobación. No basta un certificado general. La comprobación no puede estar en el futuro ni tener más de un año; la siguiente revisión no puede exceder su vigencia anual en este circuito.

Si no está acreditada para el ensayo, registre evidencia alternativa de competencia y la declaración explícita de esa condición en el informe. QMS conserva la valoración; no modifica informes clínicos ni verifica automáticamente la página del acreditador.

Ejemplo: la empresa puede estar acreditada para varias técnicas, pero no para el inmunofenotipo/matriz contratado. No marque el alcance como acreditado por disponer de un certificado corporativo. Documente la competencia alternativa y el tratamiento de la declaración en informe, o mantenga pendiente el uso hasta resolverlo.

## 6. Dossier y revisiones institucionales

Se requieren referencias recuperables al dossier, a la valoración por Responsable Técnico/facultativo designado y a la revisión de Calidad. La opción principal es seleccionar una versión PDF aprobada y vigente del Gestor Documental. Si el dossier incluye los dos dictámenes, use **Este PDF incluye también la valoración técnica y la revisión de Calidad** y, si procede, indique la página o sección en cada apartado.

QMS registra la versión exacta, recoge la huella del Gestor y comprueba el PDF al confirmar. La ficha conserva el enlace a esa versión aunque se publique otra; abrirla requiere permiso vigente de Proveedores y del Gestor Documental. El visor presenta una copia de visualización; no altera el original. Las copias de seguridad deben conservar el repositorio documental además de la base de datos.

Si el original debe permanecer en un repositorio corporativo restringido, seleccione **Referencia externa restringida**: código, edición, ubicación recuperable, autoridad/fecha y SHA-256 declarado. No se presume confidencialidad por adjuntar un documento al catálogo general. Mantenga este modo para contratos o expedientes cuyo acceso no deba compartir el catálogo general.

QMS no verifica bytes ni firmas de archivos externos y no crea firmas de terceros. **Confirmar evaluación documentada** registra quién ha revisado su correspondencia y la declaración de independencia, no sustituye por sí sola la aceptación técnica ni la contratación institucional. Deben comprobarse conflictos y decisor independiente conforme a GEN-005; no hay detección automática de conflictos personales/comerciales.

## 7. Guardar, decidir y revisar

**Guardar preparación** asigna automáticamente revisión y conserva instantánea/motivo, pero no cambia el estado actual ni levanta suspensiones. Solo puede haber una preparación abierta por alcance. Corrija libremente esa preparación con motivo, sin modificar el proveedor ni su código.

Antes de confirmar, complete conclusión, evidencias, comprobaciones expresas y próxima evaluación futura. Este circuito aplica revisión como máximo anual a todas las categorías, una decisión conservadora de implementación; no es una recomendación jurídica de periodicidad para todo proveedor C. La periodicidad proporcional más larga de categorías no críticas requeriría una ampliación validada.

Las decisiones son aprobado para el alcance, aprobado condicionado, pendiente, suspendido, no aprobado o retirado/no renovar. Solo aprobado y condicionado permiten declarar riesgo controlado/aceptación local requerida completa; ninguna decisión libera por sí misma un lote, método, intervención o equipo.

Toda decisión distinta de aprobado sin condiciones requiere restricciones/contención/acciones/comunicación, responsable activo y plazo no vencido ni posterior a la siguiente evaluación. Condicionado solo es admisible con requisitos esenciales cumplidos y riesgo controlado. Al vencer su plazo de acción o la evaluación, el resumen deja de presentarlo como aprobación actual.

Confirme con comentario y contraseña actual. La decisión es efectiva desde la confirmación real, no desde la fecha histórica de evaluación. Se conserva la anterior como histórico. No se edita ni anula una decisión confirmada: use **Preparar nueva evaluación de este alcance** para otra revisión. Las preparaciones anuladas siguen disponibles al activar su consulta.

Las revisiones iniciadas a partir de otra evaluación conservan requisitos/referencias como ayuda, pero reinician resultados a pendiente y declaraciones expresas a falso; debe comprobar y actualizar todo, incluidas evidencias y acciones. No se hereda una aprobación.

## 8. Suspensión preventiva y seguimiento

Ante riesgo significativo, utilice **Suspender preventivamente este alcance**, con motivo que identifique contención, comunicación y alternativa, evidencia y contraseña. La suspensión cambia el estado visible inmediatamente y conserva la decisión anterior intacta.

Guardar o anular un borrador no levanta la suspensión. Se exige otra evaluación confirmada y declaración expresa de reevaluación de la suspensión, con evidencias y condiciones actuales. Si la nueva decisión es pendiente/rechazada, sigue sin habilitar uso rutinario.

QMS no bloquea físicamente compras, reactivos, instrumentos, redes o actividad asistencial. La comunicación, contención real y activación de GEN-008 son responsabilidad del circuito institucional. Las acciones se referencian a los módulos originales; no hay cierre automático ni duplicación de NC/CAPA.

## 9. Listado maestro, Inventario y Calendario

El listado muestra proveedor/alcance, criticidad, decisión efectiva, restricciones, próxima evaluación y expediente. Una entidad sin evaluación cualitativa confirmada aparece pendiente, aunque hubiera puntuaciones históricas favorables. Las preparaciones por sí solas no habilitan uso rutinario.

Inventario muestra un resumen conservador de los alcances conocidos: prevalecen no aprobado/suspendido, evaluación vencida, pendiente y condicionado sobre aprobado. **«Alcances evaluados conformes» no aprueba todos los productos presentes o futuros del proveedor.** Consulte siempre el alcance y sus condiciones.

Los resúmenes y fechas se calculan en lectura; no reescriben las evaluaciones antiguas ni los estados históricos almacenados. Calendario utiliza la fecha calculada de seguimiento. No se envían correos ni avisos externos automáticos. El maestro no puede enviarse a papelera si tiene un expediente de cualificación; documente retirada/suspensión de sus alcances conservando identidad e historia.

## 10. PDF e históricos

Hay PDF del listado maestro filtrado y de cada evaluación por alcance con criterios, evidencias e historial de ese expediente. Se descargan archivos PDF reales, imprimibles desde el visor del equipo.

Los modelos usan el motor común con laboratorio, código, identificación, estado, revisión, emisión UTC, paginación y huella de contenido. La exportación registra la huella del archivo en auditoría. No equivale a firma digital cualificada ni certificación de cumplimiento ISO.

La retirada del circuito antiguo de la web no borra filas ni requiere migración. El cliente de escritorio antiguo queda fuera de este cambio; no se debe utilizar para escribir en la base web.

No Conformidades y CAPA no dependen de las evaluaciones por puntuación. La ficha por alcance permite citar incidencias, riesgos y acciones en texto; no abre ni cierra una no conformidad automáticamente. Inventario, Calendario y Revisión por Dirección siguen usando el resumen cualitativo por alcance.

## 11. Ejemplos y límites

Un mantenimiento del citómetro con informe trazable y liberación local completa puede quedar conforme para el alcance concreto. Si el tiempo de respuesta tiene deficiencias no esenciales, la decisión podría ser condicionada con mitigación, responsable y reevaluación. Si falta una verificación local necesaria para garantizar el resultado, no se aprueba ni siquiera por ser proveedor exclusivo: se contiene el uso afectado y se activa alternativa/contingencia.

Para un software FCS, una buena asistencia y coste no compensan acceso remoto no autorizado o recuperación no comprobada cuando son requisitos esenciales. Se registra la incidencia en INF/RIES y se referencia aquí, sin duplicar ni sumar otra NC.

No se generan indicadores nuevos: IND-CIT-EVAL-001 continúa como fuente de definiciones. El expediente puede aportar evidencia a disponibilidad, NC/CAPA y TAT; no calcula sus numeradores/denominadores ni certifica acreditación de terceros. La revisión anual es un control por proveedor, no otro indicador.

Quedan fuera de esta entrega la evaluación técnica automática de evidencias, la comprobación web de acreditación, integración de contratos/compras, bloqueo físico, alertas externas, aislamiento por expediente y conciliación automática de todos los códigos de alcance. Deben validarse por el laboratorio los requisitos esenciales, el alcance autorizado, independencia, modelos y custodia antes del uso operativo.

## 12. Mantenimiento técnico

Migración aditiva `20261027201125_AddSupplierQualificationControl`, tres tablas nuevas. La reversión se bloquea ante cualquier historia, incluidas preparaciones. Se conserva el maestro existente y la tabla histórica de puntuaciones, sin convertirlos en decisiones cualitativas.

Antes de aplicar se guarda una copia SQLite consistente y se compara el contenido de las 104 tablas anteriores. El ensayo de actualización conserva los 93 eventos de auditoría verificables. Las pruebas utilizan únicamente SQLite aislado y datos ficticios; no se crean proveedores, evaluaciones ni aprobaciones de prueba en la base real.

Validación final de esta entrega: 442 pruebas correctas, incluidas 36 específicas de proveedores; tres PDF de simulacro revisados visualmente, seis páginas sin texto fuera de márgenes. Migración aplicada a la base local, cinco permisos de sección añadidos, 104 tablas anteriores conservadas sin cambiar sus registros, SQLite íntegra y 93 eventos de auditoría verificables tras el arranque. Web HTTPS reiniciada; login 200 y rutas protegidas con redirección al login sin sesión. Continúa el aviso conocido del certificado de desarrollo no confiable, sin modificar su confianza ni desactivar HTTPS.
