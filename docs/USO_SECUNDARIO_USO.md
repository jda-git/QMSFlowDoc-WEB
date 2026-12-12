# Ética y uso secundario de muestras y datos

## Finalidad y ubicación

Acceso **Ética y uso de datos** en el menú, ruta `/secondary-use`. Implementa el expediente REG-CIT-GEN-005-04 del PNT-CIT-GEN-005 v4.1 facilitado: un expediente por proyecto, actividad o conjunto definido, con inventario controlado y comprobación de los lotes. No se necesita un expediente por cada FCS ni por cada sesión.

Se admiten calidad, validación/verificación, docencia interna, publicación, investigación y desarrollo de IA/producto. El registro permite documentar la clasificación y las autorizaciones; no decide por sí mismo la base jurídica, el consentimiento, la competencia de los firmantes ni la aplicabilidad de CEIm/DPD.

No incorpore datos de pacientes, FCS, consentimientos nominales ni claves de correspondencia en los campos de texto. QMS no anonimiza, procesa, entrega ni elimina esos archivos. Las operaciones materiales se realizan por personal autorizado en los sistemas y repositorios institucionales.

## Permisos y separación de funciones

En Configuración existen dos grupos independientes:

- **Uso secundario** (`SecondaryUse`): consulta de expedientes propios o asignados; creación/edición según permisos, impresión propia separada. Los roles habituales pueden consultar; Auditor no crea ni edita por defecto.
- **Custodia de uso secundario** (`SecondaryUseOversight`): consulta, impresión, edición global y decisión, inicialmente para Administración, Calidad y Dirección. La anulación administrativa de borradores exige además el rol Administrador actual. No existe borrado físico del expediente.

Los nombres concretos de permisos y su asignación se revisan en Configuración. No conceder custodia global solo para permitir participar en un proyecto. Las cuentas deben estar activas y vinculadas a un perfil activo de Personal para figurar como solicitantes o participantes; preparar, confirmar comprobaciones y registrar usos/entregas exige también ese perfil.

La autorización final no puede hacerla el solicitante. La liberación de un lote debe hacerla una persona distinta de quien lo preparó y de quien confirmó sus comprobaciones. Estas separaciones son controles del circuito implementado, no una afirmación de que la ISO exija exactamente este reparto en todos los supuestos. Una misma persona puede preparar y confirmar comprobaciones, pero no liberar después ese lote.

Las decisiones requieren contraseña vigente y quedan auditadas. Una revocación de permisos o de roles se vuelve a consultar en cada operación; no se confía exclusivamente en el rol conservado por la sesión. La contraseña de confirmación no equivale a una firma electrónica cualificada.

## 1. Crear la solicitud

1. Pulsar **Nueva solicitud** y elegir responsable y participantes de Personal.
2. Describir finalidad, alcance, material y conjunto, sin identificar pacientes. Indicar fechas de solicitud, inicio, fin y revisión. La autorización no se registra retrospectivamente: al autorizar, el inicio no puede haber pasado.
3. Referenciar el inventario de origen y su custodia. Si hay un dossier equivalente de validación, docencia o investigación aprobado, referenciarlo para no duplicar archivos.
4. Introducir cada destinatario y cada destino autorizado en una línea independiente. Marcar si se prevén entregas externas.
5. Documentar clasificación de la actividad, dudas o indicadores de investigación/producto, base y condiciones institucionales, minimización, evaluación de reidentificación y criterios de riesgo aceptable.
6. Confirmar que no se comprometen el diagnóstico, las muestras necesarias ni la prioridad asistencial, y explicar cómo se protege esa prioridad.
7. Fijar conservación, posibles obligaciones adicionales y destino final previsto. Los plazos deben proceder de la política institucional, no de valores de ejemplo.
8. Completar las autorizaciones y guardar el borrador con un motivo.

Se puede guardar un borrador incompleto, pero no preparar lotes ni utilizarlo como autorización. Al aprobar se exige evidencia suficiente y coherencia de fechas y contenido. La revisión debe quedar dentro del periodo de actividad y no superar un año desde el inicio.

### Referencias de evidencia restringida

Las evidencias se describen por código, edición, referencia recuperable del repositorio, responsable/fecha de aprobación y SHA-256 de 64 caracteres. Los datos deben corresponder a documentos reales comprobados por quien registra. QMS conserva los metadatos, pero no recupera el archivo externo ni valida su firma o contenido.

El Gestor Documental actual dispone de permisos por módulo, no de aislamiento por cada documento o expediente. No subir allí anexos nominales o sensibles suponiendo que el vínculo los hace privados. Utilizar custodia institucional restringida hasta implantar ese control documental específico.

### Seudonimización y anonimización

La seudonimización sigue siendo tratamiento de datos personales. Si existe información de correspondencia, debe mantenerse separada y protegida; en QMS solo se declara la garantía de custodia, nunca la clave ni la tabla. Un conjunto con clave no puede declararse anónimo. Para publicación, el circuito exige anonimización y riesgo residual bajo; esto no exime de las autorizaciones institucionales.

## 2. Comprobar autorizaciones y autorizar el plan

Cada categoría se resuelve como obtenida, no requerida con justificación o pendiente. No se puede autorizar mientras alguna siga pendiente. Las autorizaciones obtenidas requieren evidencia controlada. Mínimos del circuito según finalidad:

| Finalidad | Autorizaciones mínimas registradas |
| --- | --- |
| Calidad | Calidad y propietario del proceso |
| Validación/verificación | Responsable Técnico y Calidad |
| Docencia interna | Facultativo docente responsable |
| Publicación | Institución |
| Investigación | Institución y comité ético/CEIm |
| IA/desarrollo | Responsable Técnico e Institución |

También se requiere clasificación institucional si hubo dudas, indicadores de investigación/producto, destinatarios externos o riesgo residual medio. Una entrega externa exige autorización de cesión/contrato/seguridad; si hay datos personales, también DPD/privacidad. El circuito no permite un riesgo máximo residual alto. El laboratorio debe comprobar si hacen falta autorizaciones adicionales aunque no figuren como mínimo automático.

La persona con custodia revisa el dossier, añade decisión/condiciones, confirma su contraseña y autoriza. Quedan fijados el plan, participantes y evidencias. No pueden sobrescribirse como si siguieran siendo un borrador. La caducidad del periodo o de la revisión bloquea nuevas preparaciones y usos aunque el estado histórico siga mostrando que hubo autorización.

## 3. FCS e Infinicyt

Para material FCS deben constar la versión/compilación local de Infinicyt, la configuración verificada, la instrucción controlada de exportación, el método de inspección final y la evidencia de verificación local/INF-006.

Esos datos deben completarlos y aprobarlos los responsables con el software real instalado y su documentación. QMS no incorpora menús u opciones supuestos ni una rutina de anonimización. Conservar los originales asistenciales y trabajar en copias. Comprobar nombres, metadatos, campos del fabricante, comentarios y asociados; además, reapertura e integridad/concordancia de eventos, parámetros, canales, compensación y escalas según el protocolo local.

## 4. Preparar, comprobar y liberar un lote

1. En el plan autorizado y vigente, pulsar **Nuevo lote/intentona**.
2. Indicar código único dentro de esa versión, fecha real, número de elementos, inventario final controlado y destino autorizado. Para una corrección, puede referenciarse el código de un intento anterior bloqueado del mismo expediente.
3. Registrar versión/configuración efectivamente utilizadas, inspección, comparación analítica y riesgo residual justificado.
4. Completar las once comprobaciones: identificadores directos; nombres y etiquetas; metadatos finales; identificadores indirectos; repositorio restringido; autorizaciones; fechas minimizadas; integridad analítica; configuración FCS verificada; originales intactos; separación de información de correspondencia.
5. Guardar y **Confirmar comprobaciones** con contraseña. Pasa a pendiente de revisión, no a liberado.
6. Otra persona autorizada revisa el lote y decide liberar o bloquear, con justificación y contraseña.

Un fallo o una comprobación pendiente impiden liberar. «No aplicable» exige explicación y no sustituye comprobaciones obligatorias según material/protección. En FCS deben coincidir versión y configuración con las verificadas en el plan. El riesgo debe ser igual o inferior al máximo autorizado y nunca alto.

Si falla, conservar el intento bloqueado y crear otro corregido: no sobrescribir el lote ya confirmado para borrar el fallo. Un lote liberado puede retirarse/bloquearse posteriormente; se conservan ambas decisiones y sus responsables.

## 5. Registrar lo sucedido y cerrar

La liberación no documenta por sí misma el uso. En **Uso, entrega, incidencias y destino final** registrar:

- **Utilización/entrega:** lote liberado, fecha real, destinatarios y destino autorizados, alcance coincidente y condiciones. El registro no ejecuta una transferencia. No se admiten nuevos usos fuera de vigencia ni tras registrar destino final.
- **Incidencia:** descripción sin datos clínicos y referencia RIES/DPD/circuito institucional. Suspende el plan si estaba autorizado. No se envían notificaciones de brecha automáticamente.
- **Destino final:** archivo protegido, devolución o destrucción, destino autorizado y evidencia. Destrucción bloqueada antes del plazo de conservación o con obligación adicional de custodia. Registrar destrucción no borra archivos: exige evidencia de la actuación real.

Para cerrar, todos los lotes deben estar resueltos y tener destino final documentado; no puede haber borradores ni lotes pendientes de revisión. La persona con custodia, distinta del solicitante, registra cierre, motivo y evidencia. Cerrar no extingue obligaciones de retención ni acceso restringido.

Una actuación errónea puede enmendarse por custodia con motivo y contraseña: el original sigue visible y no se reutiliza como vigente. Si afecta a un expediente cerrado, este queda suspendido para resolver la inconsistencia antes de cerrar otra vez.

## 6. Cambios de finalidad o condiciones

Crear una **Nueva versión** antes de cambiar finalidad, destinatarios, material o condiciones. La nueva versión comienza en borrador y todas las autorizaciones vuelven a pendiente. La anterior no se sobrescribe ni se sustituye hasta autorizar la nueva. No se copian automáticamente sus lotes: cada conjunto final necesita su comprobación.

## 7. PDF y ejemplo

Existen PDF del expediente completo, de un lote y del listado filtrado. Respetan permisos de impresión y registran la exportación en auditoría. Incluyen identidad, versión/estado, responsables, evidencias, decisiones, historial, fecha de emisión, paginación y huella de contenido. El borrador queda identificado como tal. La huella permite contrastar contenido; no es firma digital ni prueba automática de conformidad ISO.

Ejemplo: verificación local de un panel con copias de 10 FCS. Se referencia el dossier aprobado y el inventario restringido, se define uso interno y custodia seudonimizada, y se documentan autorizaciones Técnica/Calidad y justificación de las demás. Un operador prepara el lote con la configuración local verificada, completa inspección y concordancia y confirma las comprobaciones. Calidad, distinta del preparador, libera. Después se registra la utilización, el archivo protegido y el cierre con evidencia. Si cambia el destino a un colaborador externo, no reutilizar la autorización interna: nueva versión y evaluación previa.

## Validación antes del uso real

El laboratorio debe aprobar plantilla, permisos, responsables, repositorios, retención, procedimiento de firma y configuración FCS local; ejecutar un simulacro con sus roles reales y formar al personal. Las pruebas de software no sustituyen esa validación ni las decisiones institucionales. Los simulacros automatizados se realizan en bases aisladas y no crean proyectos ficticios en la base local del laboratorio.
