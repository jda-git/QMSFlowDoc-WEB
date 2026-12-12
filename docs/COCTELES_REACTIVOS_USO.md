# Cócteles de reactivos

## Acceso y alcance

En **Inventario y Reactivos**, pulse la pestaña **Cócteles de reactivos**. El contenido aparece debajo de la misma barra que **Catálogo de Reactivos** y **Reactivos en Activo**. Los enlaces anteriores a `/inventory/cocktails` siguen abriendo esta pestaña dentro de Inventario.

El módulo separa la receta versionada del lote preparado. Un cambio de receta no modifica los lotes ya preparados ni sus etiquetas históricas. No contiene recetas preconfiguradas ni declara validación EuroFlow automática.

## Referencias de diseño

- [Protocolos oficiales EuroFlow](https://euroflow.org/protocols/): seleccionar la edición y panel aplicables. Las descargas requieren registro/autenticación en EuroFlow; no se han reproducido ni incorporado sus recetas restringidas.
- [ICCS: Antibody Cocktail Validation for Flow Cytometry, 2019](https://www.cytometry.org/web/modules/Module_16.pdf): documentar componentes/lotes, verificar estabilidad local, respetar la primera caducidad (incluida apertura) y comprobar desempeño antes del uso.

Estas referencias no sustituyen las IFU, los procedimientos ni la validación del laboratorio. No se automatizan recomendaciones universales de centrifugación, conservantes, tampón o estabilidad por fluorocromo; su aplicabilidad depende del ensayo y de la documentación validada.

## Unidades e inventario de origen

Las existencias actuales del laboratorio se cuentan en **viales**. Las recetas y preparaciones se calculan en **µL**. No se restan µL a una cantidad de viales.

QMS conserva cuánto volumen se añadió de cada lote. El preparador confirma que comprobó físicamente identidad, pipeteo y volumen disponible. El cierre/consumo real de un vial se sigue registrando por el circuito ordinario de Inventario. El módulo no mantiene un saldo volumétrico fiable de cada vial porque ese dato no está disponible en el inventario actual.

## 1. Crear y aprobar una receta

1. En **Recetas**, pulsar **Nueva receta**.
2. Indicar código propio, nombre, número habitual de determinaciones, dosis de mezcla por muestra y estabilidad local máxima en días. Cero días significa que no se conserva para otro día.
3. Añadir componentes del catálogo activo. El nombre y fluorocromo proceden del catálogo; se puede registrar el clon en la receta.
4. Especificar el volumen de cada componente **por determinación**. Incluir los tampones que formen parte de la mezcla, sin diluciones implícitas. La suma debe coincidir con la dosis. El botón **Usar la suma como dosis** ayuda a conciliarla.
5. Documentar conservación, instrucciones/orden de adición, referencia a titulación/compatibilidad/estabilidad local y criterios de QC de cada preparación.
6. Opcionalmente enlazar una versión PDF aprobada del Gestor Documental. QMS comprueba el archivo al aprobar y conserva código/versión/huella como referencia histórica.
7. Guardar el borrador. Un usuario con permiso de aprobación de Inventario lo revisa y aprueba con su contraseña.

Las recetas aprobadas no se editan: usar **Nueva revisión** con el mismo código. La aprobación de una nueva revisión deja la anterior obsoleta para nuevas preparaciones. Se puede retirar también una receta sin sustitución mediante **Pasar a obsoleta**. Las versiones anteriores permanecen disponibles para consulta.

La aprobación de receta en QMS registra una decisión identificada; no realiza una titulación ni demuestra experimentalmente estabilidad o competencia.

## 2. Preparar un lote

1. En **Lotes preparados**, pulsar **Preparar cóctel** y elegir una receta aprobada.
2. Indicar determinaciones y, si se necesita, exceso de preparación (0-50 %). El exceso aumenta todos los componentes en la misma proporción.
3. Elegir el lote fuente de cada componente. Solo se admiten reactivos activos con viales disponibles, recibidos antes de preparar y sin caducidad vencida. Una salida por consumo cambia el lote de **Liberado** a **En uso** si quedan viales; si no quedan, pasa a **Consumido**. También se admiten lotes anteriores al cambio que siguen como **Liberado** y figuran en uso según sus salidas registradas. No se cambia el estado histórico al consultarlos.
4. Si falta la apertura, puede declararse en la preparación; se registra también en el lote fuente dentro de la misma transacción. Es obligatoria si el reactivo tiene estabilidad tras apertura configurada. No se inventan fechas.
5. Introducir manualmente caducidad y ubicación. La fecha de preparación no puede ser futura ni anterior a la aprobación de la receta; el registro conserva por separado su fecha real de captura.
6. Confirmar identidad, pipeteo y volumen disponible, documentar comprobaciones y usar la contraseña del preparador.

La caducidad manual no puede superar el mínimo de:

- Fecha de preparación más estabilidad local declarada de la receta.
- Caducidad de fabricante de cualquiera de los componentes.
- Caducidad de apertura registrada o calculada a partir de la apertura y plazo configurado.

Se genera un lote único `MX-fecha-identificador`. La preparación queda **Pendiente de QC - no usar**. Se conservan receta exacta, componentes, fluorocromos, clones, lotes, caducidades, volúmenes y preparador.

### Ejemplo exclusivamente de cálculo

Una receta ficticia tiene 5 µL de componente A, 3 µL de B y 2 µL de tampón por determinación: dosis 10 µL. Para 20 determinaciones con 10 % de exceso se calculan 110, 66 y 44 µL; total 220 µL y capacidad teórica de 22 determinaciones.

El ejemplo no es una receta clínica. La capacidad teórica incluye el exceso y no garantiza recuperación íntegra del volumen: no corrige volumen muerto, evaporación o pérdidas.

## 3. QC, liberación, bloqueo y uso

- **Registrar QC conforme y liberar**: requiere aprobación de Inventario, contraseña, declaración expresa de conformidad y resultado/evidencia recuperable. Puede enlazarse un PDF aprobado de QC. El laboratorio debe comparar los parámetros pertinentes frente al lote anterior o a la preparación individual, según su procedimiento y criterios.
- **Bloquear / QC no conforme**: deja el motivo y conserva la preparación original. Una posterior liberación requiere una nueva actuación de QC conforme.
- **Registrar determinaciones utilizadas**: exige lote liberado, vigente y fuentes sin bloqueo/retirada. Resta el volumen de la dosis multiplicado por las determinaciones. No registra pacientes ni reconstruye trazabilidad de muestras clínicas.
- **Anular preparación errónea**: solo Administración con permiso de anulación; no borra ni devuelve automáticamente reactivo a los viales.

Si una fuente pasa a bloqueada, retirada o caducada, la consulta avisa y las operaciones de liberación/uso se bloquean para investigación. Un vial fuente consumido después de preparar no invalida por sí solo una mezcla anterior.

La caducidad es una condición calculada: no hace falta ejecutar una tarea nocturna para impedir uso. Un lote caducado, anulado o agotado conserva su historial. No se prolonga la caducidad editando una preparación.

## 4. Etiqueta y PDF

**Imprimir etiqueta 55 × 25 mm** abre el diálogo de impresión del navegador. Seleccionar la impresora de etiquetas, papel de 55 × 25 mm y escala del 100 %, sin ajustar al papel. **Descargar PDF de etiqueta** es una opción separada con el mismo tamaño de página. Ambos formatos incluyen nombre, lote generado, composición, preparación/caducidad, dosis por muestra, determinaciones teóricas y estado al emitir.

Si el contenido no cabe a un tamaño legible, continúa en otra etiqueta del mismo tamaño e identificada con el mismo lote. No se omiten componentes; deben conservarse juntas. No se imprime automáticamente en una marca de impresora ni se configura su controlador.

La etiqueta pendiente de QC no habilita uso. Una etiqueta ya impresa no cambia al bloquearse o caducar el lote: comprobar siempre el estado actual en QMS y gestionar la retirada/reimpresión física.

**PDF ficha e historial** presenta el registro completo de preparación y actuaciones, con trazabilidad de fuentes, volúmenes y autores. **PDF receta** conserva la composición y los criterios de esa versión.

## Permisos y seguridad

Se utilizan los permisos actuales de Inventario:

- Lectura: recetas, lotes y ficha.
- Creación: borradores de receta y nuevas preparaciones.
- Edición: corrección de borradores y registro de uso.
- Aprobación: aprobar/retirar recetas, QC/liberación y bloqueo.
- Impresión: PDF de receta, lote y etiqueta.
- Anulación: Administración y permiso de borrado de Inventario, sin borrado físico.

La lectura de evidencia documental exige además permiso de Documentos. Las decisiones verifican contraseña/cuenta actual. Los cambios de negocio y su auditoría se guardan de forma atómica; un fallo de firma no deja una preparación parcial. Los componentes y actuaciones no se sobrescriben; las huellas se enlazan con la auditoría protegida.

## Despliegue y validación de uso

Migración aditiva `AddReagentCocktails`: tablas de recetas, preparaciones, componentes y actuaciones. No convierte reactivos existentes en recetas ni crea preparaciones ficticias.

El laboratorio debe validar recetas, referencias de estabilidad, criterios de QC, permisos, impresión y adaptación a su flujo real antes del uso asistencial. El registro no equivale por sí solo a cumplimiento ISO 15189 ni a validación clínica.
