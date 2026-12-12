# Evaluación de cobertura externa por método

Versión técnica 1.0-cobertura-revisada, 29/10/2026. Componente local de trabajo para B de I-05. No es aprobación de IND-CIT-EVAL-001 ni acreditación o autorización clínica.

## Dónde se encuentra

EQA/PEEC → Evaluar cobertura por método, ruta /eqa/coverage. También desde el inventario B de I-05. No se duplica el menú lateral. El inventario anterior conserva su propósito: vínculos e inscripciones NO equivalen a cobertura aprobada.

La consulta muestra todos los métodos ACTIVE y conserva los expedientes de métodos que después dejan de estar activos como históricos, fuera del denominador y exportables. No se importan aprobaciones ni se asigna necesidad por defecto.

## Circuito

1. Pulse Ver expediente junto al método.
2. Clasifique explícitamente si requiere cobertura o si no la requiere. En ambos casos documente justificación y alcance: parámetros, paneles, muestras, configuraciones y limitaciones relevantes.
3. Si requiere cobertura, elija programa EQA/PEEC, alternativa evaluada o sin cobertura. Indique frecuencia/plan, criterios, ejecución/participación y resultados, evaluación y brechas. Un programa que cubre un panel no acredita automáticamente todos los usos del método: corresponde al revisor justificar el alcance completo o declarar la brecha.
4. Seleccione una versión de evidencia del Gestor Documental: por ejemplo un informe de evaluación EQA, evaluación de alternativa o justificación de no necesidad. Puede ser un PDF aprobado en ese gestor; no es necesario copiar resultados individuales al expediente.
5. Introduzca inicio/fin de vigencia y fecha de revisión. No hay periodo impuesto por defecto. La fecha de registro/aprobación es la real; un inicio anterior no crea una aprobación histórica retrospectiva.
6. Guarde el borrador con motivo. Cada guardado añade una entrada conservada, no borra anteriores ni modifica una aprobación.
7. Revise el borrador guardado y confirme la comprobación de la evidencia. El aprobador introduce su contraseña actual y una conclusión/motivo. Cambios sin guardar bloquean el botón de aprobar.
8. Una nueva aprobación sustituye la anterior para la consulta actual, conservándola en la historia. Una retirada por error exige administrador real, contraseña y motivo, no borra nada y no reactiva una aprobación anterior. No se impone una segunda persona distinta: se exige autoridad vigente del módulo y confirmación de identidad.

No requiere cobertura: seleccione sin cobertura y conclusión no evaluada. No puede llevar mapping ni declararse conforme. Su justificación necesita la misma revisión/evidencia para evitar excluir métodos sin fundamento.

Sin cobertura: puede aprobarse la clasificación de que requiere cobertura y la brecha documentada, pero nunca conformidad. Permanece en el denominador, fuera del numerador. No se crea una CAPA automáticamente: tramite las medidas que correspondan en el circuito existente.

## Comprobaciones de fuentes

- Método actual: versión identificada y APPROVED con autor/fecha, y fecha efectiva no futura. Los cambios de versión o campos técnicos relevantes invalidan la clasificación local hasta nueva revisión.
- Evidencia documental: versión actual, no candidata, aprobada y en vigor, con autor/fecha y SHA-256 válida. No eliminada, obsoleta, de vigencia urgente o con revisión vencida. El archivo se lee y verifica contra su huella al aprobar; queda fijado el ID de versión, no solo el documento.
- EQA: mapping de ese mismo método, programa activo no eliminado e inscripción CONFIRMED fechada al corte del año local actual. La inscripción no prueba participación: el revisor debe contrastarla y documentarla en los campos/evidencia. Cambiar el alcance/programa o perder inscripción/vigencia deja de computar cobertura; no borra la evaluación.
- Alternativa: no usa mapping EQA. Debe estar ejecutada y evaluada contra criterios documentados, con conclusión y evidencia aprobadas. QMS no certifica por sí mismo la equivalencia técnica ni la suficiencia del estudio.
- La consulta comprueba metadatos actuales. El archivo completo se verifica al aprobar, no en cada consulta; para integridad de los ficheros en custodia use también el circuito del Gestor Documental. No se presenta la consulta como verificación continua de todos los bytes externos.

## Recuento local y límites

Universo técnico: métodos ACTIVE actuales, incluidos los que aún no tienen expediente o clasificación válida. Los históricos no cuentan. Cada método cuenta una vez.

Solo se muestra una proporción local si todos los métodos activos tienen clasificación aprobada y vigente. Numerador: los que requieren cobertura y tienen EQA/alternativa revisada conforme y vigente. Denominador: todos los que requieren cobertura según revisión vigente. Los justificados como no requeridos se muestran aparte. Si falta clasificación, una revisión vence, hay estados de método no reconocidos o el denominador es cero: No calculable. Un estado desconocido no se trata silenciosamente como baja/obsoleto.

La aprobación exige revisión dentro del periodo de vigencia; las fechas se consideran inclusivas. Una nueva necesidad por cambio de cartera o una brecha sobrevenida requiere valoración. Una consulta actual no reconstruye cartera ni evidencia a 31 de diciembre.

Aunque la proporción alcance 100 %, no acredita que el catálogo sea completo ni cierra I-05 institucional. Falta validar fuentes, alcance, participación real y configuración institucional con el laboratorio. El componente A (rondas evaluables recibidas y causas/exclusiones) continúa separado y no se sustituye por este registro.

## Permisos y trazabilidad

Lectura: EQA, Calidad, Métodos y Documentos. Guardado: además edición EQA. Aprobación: edición y aprobación EQA. Retirada: además rol Administrador actual. PDF: impresión en todos los módulos incluidos. Se resuelve cuenta activa/no bloqueada y permisos actuales, no un rol antiguo en el navegador.

Las entradas son inmutables en la capa de persistencia; cambios legítimos se añaden. La identidad de cada expediente y cada entrada se contrasta con la auditoría autenticada mediante la clave externa. Manipulación o desaparición de entradas impide consultar/aprobar/exportar como válido. No se cambia la clave ni se añaden secretos a los registros.

## PDF y ejemplos

PDF por expediente: método, estado al corte, emisor/fecha, aprobación actual y borrador si existe, datos completos del formulario e historia íntegra; evidencia con código, versión, ID y huella. Las fuentes completas quedan conservadas y vinculadas a la auditoría. Exportación con SHA-256 de los bytes finales auditada antes de entregar. Es una copia trazable, no firma digital, PDF cifrado o custodia definitiva.

Ejemplo EQA: un método de subpoblaciones incluye los paneles y parámetros cubiertos, calendario, participación real y evaluación frente al proveedor; se fija el informe aprobado y el mapping de ese método. Aprobar un mapping sin informe/participación no es suficiente.

Ejemplo alternativa: para un panel sin programa adecuado, documente la alternativa efectivamente ejecutada, contraparte/referencias, criterios previos, resultados, interpretación y límites; vincule su informe aprobado. Si solo hay una propuesta, no marque conformidad vigente.

Ejemplo de brecha: un método requiere cobertura, pero no tiene EQA/alternativa ejecutada suficiente. Registre sin cobertura, conclusión no conforme/no evaluada y el plan de regularización. Su clasificación puede aprobarse; no contará como cubierto.

Ejemplo de recuento: tres métodos activos; dos requieren cobertura y solo uno está cubierto; el tercero tiene exclusión justificada vigente → proporción local 1/2 = 50 %. Si falta revisar el tercero, no se muestra porcentaje en vez de excluirlo silenciosamente.
