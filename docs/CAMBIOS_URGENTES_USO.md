# Cambios documentales urgentes y regularización

## Alcance

Acceso en Gestor Documental → Publicación programada, ruta `/documents/publications`. Se amplía el expediente equivalente REG-CIT-GEN-006-02, sin otro registro paralelo ni acceso lateral. Funciona con iniciales y sucesoras. No convierte un PNT sin aprobar en operativo.

El circuito permite fecha prevista de hoy tras autorizar un plan urgente. Conserva los controles técnicos y de Calidad, aprobación por otra persona distinta del autor de carga, lecturas nominales exigidas y decisión final de publicación. Es una implementación conservadora: no permite aplazar la competencia, autorización, validez del método o instrucciones esenciales. Tampoco permite dejar pendiente la evidencia adicional de formación si el control previo la exige como condición de aprobación. Solo se regularizan posteriormente trámites documentales expresamente identificados.

La aplicación no certifica competencia ni conformidad ISO. El laboratorio debe validar esta modalidad, las personas autorizadas y los modelos antes de su implantación. Si no se garantiza uso seguro, suspender la actividad o activar Continuidad/GEN-008; QMS no detiene citómetros ni recoge copias físicas.

## Preparar y autorizar

1. Preparar el documento inicial o la sucesora por el circuito habitual, conservando la base si existe.
2. Abrir el expediente y desplegar **Autorizar o corregir urgencia antes de aprobar**.
3. Explicar motivo y riesgo de esperar, alcance/personal, medidas esenciales de seguridad, validez del método, competencia y autorizaciones/supervisión. Referenciar las instrucciones esenciales y su comunicación comprobada, y diferenciar los trámites documentales que sí quedarán pendientes.
4. Elegir responsable con perfil y cuenta activos, vigencia temporal hasta una fecha (día incluido) y fecha límite de regularización no posterior a esa vigencia. Los siete días sugeridos solo son un valor del formulario, no política institucional; los dos años son un límite técnico, no un plazo recomendado.
5. Marcar la declaración de seguridad e introducir la contraseña del usuario actual en el campo inferior. Pulsar **Autorizar plan urgente**. Requiere aprobación en Documentos/Publicación y perfil activo en Personal. Se conservan autor, fecha real y plan completo en historial/auditoría; todavía NO está vigente.

El plan puede corregirse mientras el expediente está en preparación, siempre con otra decisión identificada y sin borrar el plan anterior del historial. Después de aprobar contenido no se amplían plazos ni se sustituyen responsables silenciosamente. Un cambio sustantivo requiere cancelar/replantear antes de publicar o una nueva actuación documental después.

## Revisar, aprobar y publicar

Completar control previo, dictamen técnico y Calidad. En el tipo de cambio se mantiene inicial/mayor/menor según contenido; la modalidad urgente es una autorización separada en el expediente de publicación. Referenciar allí el plan y condiciones temporales. Seleccionar hoy como fecha prevista si procede, o una posterior dentro de los plazos urgentes.

La persona que aprueba debe ser distinta de quien cargó el PDF. Si el control exige lectura nominal, seleccionar destinatarios: no se elimina por urgencia. Las lecturas se confirman personalmente antes de publicar; pueden completarse el mismo día. La formación práctica que es esencial no se sustituye por una lectura.

Con condiciones comprobadas, publicar con declaración, evidencia y contraseña. Se fijan fecha real de efecto y límite temporal de esa versión. No se activa por reloj ni se antedata. El documento maestro conserva la revisión ordinaria y la versión añade su límite urgente independiente.

## Seguimiento y cierre

Las urgencias publicadas pendientes de regularización siguen visibles sin activar el filtro de finalizadas. Abrir ficha para ver responsable, plazos y advertencias; exportar expediente/listado en PDF para seguimiento. No se envían automáticamente correos, Telegram ni alarmas al equipo.

Antes de terminar la vigencia temporal, abrir **Regularizar o cerrar por retirada/sustitución**. Indicar evidencias de formación/comunicación formalizadas, índice, copias, referencias, eficacia y conclusión/acciones. Completar todos los campos de la referencia aprobada de cierre: código, edición, repositorio, custodio/aprobador, fecha y SHA-256. QMS conserva la referencia, no descarga el archivo externo ni valida su firma.

Confirmar con contraseña y permisos de aprobación de Documentos, Publicación y Revisión, además de perfil activo. Si se mantiene la misma versión segura, comprobada e íntegra dentro de la vigencia, el cierre elimina el límite temporal operativo. No cambia PDF, versión, aprobación original, fecha de efecto ni próxima revisión ordinaria. El plan original, los plazos, el cierre y su fecha real permanecen en expediente/auditoría. No puede sobrescribirse el cierre. Si hay una sucesora abierta, resolverla primero para no cambiar sus condiciones de base.

Si se cierra tras el plazo de regularización pero aún dentro de vigencia, el PDF indica fuera de plazo. Documentar desviación, impacto y acciones; no se cambia la fecha límite original ni se crea una NC automáticamente.

## Vencimiento y retirada

Al vencer la vigencia temporal, no se rehabilita mediante regularización ni revisión periódica sin cambios. El servidor bloquea consulta/impresión ordinaria del PDF operativo, nuevas copias y confirmación de lecturas de esa fuente. En la ficha se avisa NO USAR. La aprobación y el historial no se borran ni se marcan retrospectivamente como inexistentes.

Tramitar una sustituta aprobada o retirar/marcar obsoleta la fuente según el circuito del laboratorio; suspender la actividad o activar contingencia cuando corresponda. Cerrar entonces marcando **retirada/sustitución ya efectuada**, con evidencia. El servidor comprueba que esa versión ya no siga operativa en QMS. No restaura automáticamente la base anterior. Un responsable inactivo no se sustituye silenciosamente; resolver la situación por una actuación autorizada.

Las copias de una fuente urgente necesitan fecha final no superior al límite de la versión; su revisión no amplía ese límite. Las copias físicas/downloads anteriores no se revocan a distancia: su retirada y comunicación son responsabilidad del centro. La revisión sin cambios no regulariza ni prorroga una autorización urgente.

## Ejemplo

Se detecta una instrucción insegura de preparación. Se crea la sucesora 2.1 sin retirar todavía 2.0, se documenta el riesgo, personal afectado, instrucción segura inmediata, supervisor y vigencia temporal de siete días decidida por el responsable. Tras revisión técnica/Calidad, otra persona aprueba con fecha prevista de hoy. Los lectores exigidos confirman y se publica. Antes del límite se incorpora el acta de formación y se comprueba el índice/retirada; se referencia la evidencia y se regulariza. Si llega el vencimiento sin resolver, no se extiende la autorización: se sustituye/retira y se registra el cierre con la decisión real.

## Instalación y límites

Migración `20261027182857_AddUrgentDocumentPublications`: columnas nuevas anulables, sin modificar registros previos. Aplicar con la web detenida y copia consistente previamente ensayada. La reversión se bloquea si existen planes, cierres o vigencias urgentes para no destruir historia. No usar código antiguo contra la base nueva ni borrar expedientes para forzar la reversión.

Este circuito no incluye enmiendas de responsables/plazos después de aprobar, reapertura de cierres, suspensión automática de actividad asistencial ni un gestor completo de formación práctica. Tampoco crea aprobaciones o regularizaciones retrospectivas.
