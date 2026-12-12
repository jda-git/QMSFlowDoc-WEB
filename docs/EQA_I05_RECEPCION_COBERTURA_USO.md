# I-05: recepciones EQA y conciliación de cobertura

Consulta 1.0-recepcion-inventario, 29/10/2026. Diseño IND-CIT-EVAL-001 v2.1, aún pendiente de aprobación. No cierra I-05 institucional ni autoriza uso clínico.

## Acceso

EQA/PEEC → I-05: recepción y cobertura, ruta /eqa/indicators. También desde Mejora Continua → Indicadores y la concordancia; sin duplicar el menú lateral.

Lectura: Calidad y EQA. B exige además lectura en Métodos; puede consultar solo A si no tiene ese permiso. No se rebaja silenciosamente un ámbito solicitado. PDF exige imprimir en todos los módulos incluidos, con nueva comprobación después del render. Cuenta activa/no bloqueada y roles actuales de la base. No modifica resultados, métodos, indicadores, objetivos, aprobaciones o acciones: solo audita su exportación.

## A. Año de recepción

Escriba año y pulse Consultar. La cohorte usa RealReceiptDate, no Year ni la fecha del informe. Una ronda Year 2025 recibida el 02/01/2026 pertenece a recepciones 2026; una Year 2026 recibida el 31/12/2025 no. El corte es el día local actual Europe/Madrid con captura UTC. Estados y datos disponibles AHORA, no reconstrucción histórica al 31 de diciembre. Una recepción 2025 puede tener evaluación 2026 computable al corte actual: no es su resultado a 31/12/2025.

El laboratorio confirma por mensaje el 29/10/2026 que SATISFACTORY, ACCEPTABLE y ACCEPTABLE_WITH_OBSERVATIONS se consideran satisfactorias. Se conserva el desglose; no cambia resultados originales. Criterio de diseño confirmado, no aprobación institucional de configuración/metas.

Computable: EVALUATED/CLOSED/CLOSED_WITH_ACTIONS, resultado entre las cuatro categorías evaluables (las tres anteriores y UNSATISFACTORY), evaluación interna informada, no anterior al día de recepción ni posterior al corte. Si hay fecha de envío, su día no puede preceder a recepción, superar el corte ni ser posterior a evaluación. Se comparan calendarios guardados, sin reconstruir zona/instantes históricos.

Proporción OBSERVADA = satisfactorias computables / (satisfactorias + UNSATISFACTORY computables). Cero denominador: No calculable. No equivale a completar el viejo porcentaje UNSATISFACTORY por Year hasta 100.

Canceladas, NOT_EVALUABLE declaradas, pendientes, códigos desconocidos y cronologías incoherentes se muestran aparte sin convertirlos en satisfactorios. Juntos forman una partición de las recepciones seleccionadas. Futuras quedan fuera del corte. Se cuentan fechas ausentes globales y subconjunto de Year coincidente, sin adscribirlas por ello a la cohorte. Papelera/padres ausentes o eliminados se excluyen, mostrando solo el recuento afectado, no su contenido.

Sin envío registrado no equivale a no participación. Un comentario libre tampoco es causa acreditada de exclusión/no evaluabilidad. El registro estructurado se encuentra ahora en /eqa/round-reviews: debe cumplimentarse, revisarse y validarse con el laboratorio; véase EQA_EVALUABILIDAD_RONDAS_USO.md. Esta consulta de fuentes no aplica sus decisiones ni reemplaza su proporción observada. Un 100 % observado puede coexistir con pendientes y no acredita todas las recibidas ni la aprobación institucional de configuración.

## B. Inventario actual, no porcentaje de cobertura

Incluye TODOS los métodos ACTIVE actuales, aunque falten versión/fecha efectiva o haya datos futuros, para no inflar cobertura excluyendo problemas. Muestra coincidencias de versión actual con versión APPROVED fechada al corte; no certifica informe o vigencia clínica.

Vínculos de mappings/programas no eliminados: identificadores, estado actual y nivel declarado. Completa es incluso valor por defecto, no prueba cobertura completa. Dos vínculos de un método no son dos métodos. Vínculos sin método activo identificable se separan para conciliación.

Inscripciones del año local ACTUAL, independiente del año A. Se identifican CONFIRMED con fecha informada válida no posterior al corte; se señalan confirmadas sin fecha o futuras. Un programa suspendido/histórico no desaparece: se muestra su estado actual.

B en esta consulta de fuentes NO tiene porcentaje: mapping e inscripción no bastan; sin vínculo no demuestra ausencia de alternativa externa. El registro revisado se encuentra ahora en /eqa/coverage, con clasificación de necesidad, alcance/frecuencia/participación y alternativas aprobadas con vigencia/evidencia; debe cumplimentarse y validarse con el laboratorio. Su proporción es local y condicionada a clasificación vigente de todos los métodos activos. No se inventan datos, numeradores ni aprobaciones. Véase EQA_COBERTURA_METODOS_USO.md.

## PDF y ejemplo

El PDF hace una nueva captura con los mismos filtros mostrados: no promete repetir exactamente la consulta anterior si cambian los datos. Incluye centro, emisor, corte, reglas, recuentos, TODAS las rondas y, si se solicita B, inventario/vínculos. Es un informe íntegro, potencialmente extenso, con IDs para contrastar fichas.

Huella de instantánea y bytes finales registrada en auditoría HMAC antes de devolver el archivo. Revocación, bloqueo o fallo de auditoría impiden entrega. No es firma digital, PDF cifrado, custodia definitiva ni certificación ISO. Sin pacientes, muestras/resultados EQA detallados, scores, comentarios libres, credenciales, costes o anexos.

SIMULACRO: tres satisfactorias computables (una de cada categoría) y una UNSATISFACTORY → 3/4 = 75 %. Cinco pendientes/incoherentes, una no evaluable y una cancelada se mantienen visibles; ese 75 % no se presenta como I-05 institucional completo. Un método con dos mappings sigue siendo uno y no queda acreditado como cubierto por tenerlos.
