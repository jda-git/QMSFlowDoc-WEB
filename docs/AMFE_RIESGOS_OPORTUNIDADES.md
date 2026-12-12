# Maestro AMFE y oportunidades

Adaptación técnica iniciada el 12/12/2026. No constituye validación clínica ni aprobación institucional del PNT o del anexo.

## Acceso

Mejora Continua → Riesgos AMFE y oportunidades, ruta /improvement/amfe.
Requiere sesión autenticada y permisos vigentes de Calidad. Se conservan las tablas y los informes P×I para instalaciones con histórico; no se convierten en AMFE ni se les inventa detectabilidad.

## Decisiones del laboratorio

- QMS es el maestro; PDF y CSV son copias de consulta.
- NPR = P × S × D, componentes 1-5. Bajo 1-14, moderado 15-35, alto 36-59 y crítico a partir de 60, salvo override.
- Override cuantitativo: S=5 y P×D≥8. También se declaran supuestos cualitativos de identidad del paciente, integridad crítica de datos y riesgo vital.
- AMFE-16 incorpora el supuesto vital y no se mantiene como moderado por el mero producto 30.
- S es común a la evaluación inicial y los dos residuales. Una nueva evaluación factual de severidad requiere una nueva revisión, no alterar la severidad residual para conseguir aceptación.
- El override inicial se conserva. Dirección puede levantar el override CUALITATIVO del residual observado con evidencia verificada, contraseña y justificación. Nunca se anula por ello el override cuantitativo que siga cumpliéndose.
- Dirección o Responsable de Calidad pueden aprobar metodología/fichas y aceptar riesgos ordinarios. Solo Dirección puede levantar el override residual o aceptar excepcionalmente un residual alto/crítico.
- La pertenencia aislada a Administrador no concede autoridad clínica. Para ejercer Dirección, el usuario debe tener además un rol vigente Director, Dirección o Direccion y permisos de Calidad. Las reclamaciones antiguas de rol conservadas en sesión no bastan.

## Puesta en marcha

1. Cargar en el gestor documental el anexo/procedimiento y tramitar su versión aprobada por el circuito documental. El módulo permite elegir versiones aprobadas con código, título y edición.
2. Abrir Metodología y escalas. Revisar la propuesta, umbrales, sentido de D, criterios y rodaje mínimo de 3-6 meses, o prueba trazadora documentada.
3. Vincular la versión documental, guardar en borrador, registrar revisión y aprobar con contraseña desde una cuenta con autoridad clínica.
4. Abrir cada AMFE y seleccionar la revisión metodológica aprobada. Completar recursos, responsables, plazos y próxima revisión. Los borradores del anexo son resúmenes para revisión local, no una transcripción certificada ni prueba de controles reales.
5. Guardar y revisar la ficha; su aprobación se refiere a esa revisión concreta. Una edición posterior vuelve a borrador e invalida operativamente la aprobación, aceptación y levantamiento de override anteriores, conservándolos en el historial.
6. El residual previsto no permite aceptación. Para el observado: registrar implantación, persona verificadora, fecha real, fundamento (rodaje o trazadora), resultados y versión documental de evidencia. Se comprueba la huella del archivo antes de la decisión.
7. Dirección autoriza, si procede, el levantamiento del override cualitativo residual. Después se registra la aceptación ordinaria o excepcional, con motivo/condiciones y próxima revisión.

No hay aprobación ni activación automática de escalas al guardar. Una ficha sin método aprobado queda pendiente de valoración formal. Las hipótesis, incertidumbre y contención inmediata pueden guardarse en borrador sin exigir estadísticas completas.

## Oportunidades

Registro independiente OPP-XX, sin puntuación de fallo. Se guarda ámbito, origen, beneficio, factibilidad, recursos, riesgos introducidos/controles, responsable y plazo. La aprobación autoriza la propuesta; cerrar exige evidencia documental del beneficio conseguido. La retirada motivada conserva el expediente y sus revisiones.

## Referencias y seguimiento

Las referencias a NC, CAPA, reclamaciones, EQA, indicadores, métodos, equipos y documentos se eligen del catálogo accesible y se validan en servidor. No crean acciones paralelas ni cierran automáticamente el expediente de origen.

El calendario incorpora próximas revisiones y plazos de AMFE/OPP. Para aprobar una ficha, la próxima revisión es como máximo trimestral si el riesgo inicial es alto/crítico y anual para los demás; el laboratorio puede fijar una fecha anterior. El cuadro de Mejora Continua separa P×I, AMFE aprobados y borradores; no los mezcla en una sola puntuación.

Tras la primera aprobación formal de metodología AMFE, una NC crítica/recurrente o con referencia AMFE no puede cerrarse sin revisión aprobada/aceptada y actualizada de los riesgos vinculados. También se aplica al paso final de verificación/conciliación CAPA según su circuito. No se activa este requisito únicamente por instalar la pantalla o preparar borradores.

Las entradas nuevas siguen necesitando vinculación y valoración por el equipo: no se interpretan automáticamente eventos EQA, incidentes IVD o quejas para asignar puntuaciones ni dar por verificada una eficacia.

## Historial, informes y custodia

Cada revisión se añade sin editar ni eliminar las anteriores y está ligada a un evento de la cadena HMAC. Se comprueba la historia antes de leer, decidir o exportar. Los cambios concurrentes se rechazan con un token de revisión.

El PDF individual incluye datos, metodología fijada, tres evaluaciones, evidencia, decisiones e historial. El PDF general reúne las fichas actuales y las oportunidades; no recorta la lista a las filas visibles. El CSV conserva cada evaluación en una fila separada y las oportunidades sin NPR, con protección frente a fórmulas de hoja de cálculo. Las descargas quedan auditadas con huellas de instantánea y archivo. No son nuevos originales aprobados ni se archivan automáticamente como versiones documentales.

Conservar matrices, revisiones y actas según el plazo del PNT (10 años o el superior aplicable), con los respaldos y controles de acceso del centro. La ausencia de borrado en esta pantalla no sustituye una política institucional de conservación ni el ensayo periódico de restauración.

## Transición de esta base de prueba

La retirada P×I fue autorizada expresamente por el usuario. La herramienta tools/QMSFlowDoc.AmfeTransition exige base existente, recuento esperado y confirmación de datos de prueba, con QMS detenido. Verifica auditoría, aplica la migración aditiva, conserva una instantánea del conjunto retirado en auditoría y no modifica otros registros.

La marca AMFE.TrialPxiRemoved evita que la importación antigua de arranque reponga esos riesgos. Se preparan 20 AMFE, 6 OPP y una propuesta de metodología, todos borradores. El autor del mantenimiento se identifica como operador Windows, no como una firma clínica de un usuario de QMS.
