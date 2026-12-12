# PDF de Métodos, validación e incertidumbre

Actualización: 29/10/2026. Modelos de consulta `QMS-MET`, versión 1.0. No sustituyen la aprobación de los informes institucionales, la revisión científica o la validación del laboratorio frente a sus PNT.

## Acceso y botones

En **Métodos, validación e incertidumbre**, `/methods`:

- **PDF del listado de métodos**: todos los métodos guardados, incluidos borradores y obsoletos, ordenados por código/ID.
- **Expediente PDF**, en cada fila y en la ficha del método: datos del método, todas sus versiones y parámetros estructurados, y todas sus incertidumbres guardadas.

En **Ver ficha**, `/methods/{id}`:

- **Estudio PDF**, en cada versión: estudio guardado, autoría/aprobación declaradas, referencia del informe y parámetros propios de esa versión.
- **Parámetro PDF**, en la tabla de parámetros registrados: un único parámetro, con contexto mínimo del método/versión. No incluye el estudio completo del padre, parámetros hermanos, su informe o incertidumbres.
- **Incertidumbre PDF**, en su fila: un único registro de incertidumbre y contexto mínimo del método, sin asignarlo a una versión que el modelo no guarda.

La nueva tabla de parámetros permite su consulta y descarga sin entrar en edición. No modifica el formulario ni el circuito de preparación/aprobación de versiones. Los botones requieren lectura e impresión de **Methods**, no permiso de edición; los controles de edición, eliminación y obsolescencia permanecen independientes.

La consulta se realiza de nuevo al descargar: no utiliza ediciones sin guardar ni garantiza reproducir una tabla abierta antes de cambios concurrentes. No hay recorte a 500 filas. Los registros de una versión/parámetro/incertidumbre se comprueban en servidor contra su método/versión seleccionados; un ID cruzado, ausente o un ámbito incoherente se rechaza.

## Contenido del expediente

La ficha reúne los datos funcionales guardados del método:

- Código, nombre, categoría, estado, clasificación regulatoria y tipo de resultado.
- Uso previsto, muestras, magnitudes/poblaciones/denominadores y requisitos preanalíticos.
- Equipo/software/configuración, panel y reactivos críticos descritos, adquisición/compensación/unmixing/análisis, intervalo de medida, límites de decisión y limitaciones.
- Etiqueta de versión actual, fecha efectiva, revisión, creación/actualización, notas y referencia del PNT.

Después incluye todas las versiones guardadas, incluidas históricas/obsoletas y sus parámetros. No interpreta un estado desconocido como aprobado ni convierte una conclusión «CUMPLE» en aprobación del método. La clasificación CE-IVD, CE-IVD modificado o in-house se conserva tal como está registrada; el PDF no decide que el diseño, datos o evaluación sean suficientes para ella.

**Limitación histórica importante:** la ficha técnica actual del método no se guarda aquí como una instantánea de cada versión aprobada. `CurrentVersion` es una etiqueta de texto, no un ID inequívoco. El PDF no atribuye retrospectivamente el alcance clínico/configuración actual a una versión histórica, ni corrige divergencias entre etiquetas y estados.

## Estudios y parámetros

El estudio de versión conserva descripción del cambio, fabricante/kit, IFU declarada, alcance, criterios, diseño, fuentes de datos, autor/fecha de creación, aprobador/fecha y referencia del informe.

El parámetro conserva característica evaluada, parámetro concreto, resultado, número de experimentos, criterio, diseño, muestras/niveles, fuentes, conclusión, notas y documento de evidencia. Estos son los resultados guardados: no se recalculan estadísticas ni se comprueba su concordancia científica con los criterios.

El modelo de parámetro no guarda fecha/autor del ensayo o verificación individual separados: no se inventan a partir del autor o aprobación de la versión. Los nombres/fechas declarados no acreditan por sí solos identidad autenticada, independencia, firma o aprobación inmutable de esta copia.

## Incertidumbre

Incluye magnitud/analito, valor U y unidad guardados, factor de cobertura k y nivel de confianza declarado, fecha de estimación, rango aplicable, periodo/fuentes de datos, método de cálculo, uso clínico, revisión, notas y referencia de evidencia.

Los números se presentan con representación de ida y vuelta del `double` guardado y separador decimal de formato invariante, sin redondeo adicional para ocultar precisión. Esto no convierte el tipo numérico original en una magnitud exacta. No se calcula U/k, no se infiere un nivel de confianza, no se convierten unidades ni se combina el registro con IQC/EQA actuales. Si el valor es no finito se señala expresamente como no interpretable; no se reemplaza por cero.

Las incertidumbres enlazan al método, no a una versión concreta. Su ausencia no significa incertidumbre cero ni inaplicabilidad justificada. El PDF no acredita trazabilidad metrológica o aceptación clínica.

## Referencias documentales y exclusiones

Se conserva el ID de cada PNT, informe o evidencia. Solo se consultan código/título/estado/papelera actuales si el emisor dispone además de lectura e impresión vigentes de **Documents**. Sin ambos permisos, se omiten esos metadatos y no se consulta existencia o contenido. Si se incorporan, Documents se comprueba otra vez antes de entregar.

Las referencias históricas a obsoletos/papelera se muestran como tales, sin reactivarlas ni sustituirlas. No se abre el archivo, no se comprueba firma/hash, no se descarga un anexo ni se identifica una edición documental histórica. Documento no localizado se declara sin inventar su eliminación.

Se excluyen los campos técnicos heredados `DocumentPath` y `ReportPath`, tokens de concurrencia y datos internos de cuentas. Las fuentes/notas son texto registrado por el usuario: el laboratorio debe evitar incluir identificadores de pacientes o datos sensibles innecesarios.

No se incorporan autorizaciones nominales, asociaciones de reactivos, FCS, IQC/EQA, cartera o auditoría global. Tienen registros y permisos propios; no se presume su inexistencia porque no aparezcan en estos PDF. La descripción de panel/reactivos críticos sí es un campo del método y se conserva en el expediente.

## Seguridad, trazabilidad y conservación

La captura es transaccional y sin seguimiento EF. Los permisos se resuelven con roles actuales de la cuenta; se exige actividad y ausencia de bloqueo antes de capturar y antes de entregar los bytes. Revocación o fallo al guardar la auditoría impiden la descarga. No se crean métodos, versiones o evaluaciones por imprimir ni se modifican estados/aprobaciones.

Cada copia incluye emisor actual, captura UTC, ID de emisión, versión del modelo y huella de instantánea. Las fechas de origen se imprimen sin convertir ni inferir una zona no guardada. Se registra `EXPORT_METHOD_PDF` en auditoría HMAC antes de entregar, con ámbito/IDs, captura y huellas de instantánea/PDF final.

La descarga es directa desde memoria, sin archivo de exportación persistente en el servidor. El PDF no está firmado digitalmente, cifrado o archivado automáticamente y no certifica conformidad ISO 15189. El laboratorio debe validar plantillas, destinos, acceso, conservación, respaldo y concordancia con PNT/informes aprobados. La huella por sí sola no es una firma o prueba independiente de la integridad del PDF descargado.

## Pendiente fuera de esta fase

Validación científica/institucional del contenido y modelos, versionado histórico del alcance y vínculos de evidencias, autoría/fecha estructuradas de ensayos cuando se requieran, custodia definitiva y exportaciones por lotes/subconjuntos. No se cambian en esta fase fórmulas o criterios de aprobación. La adaptación común de IQC/EQA y Ambiental continúa en bloques separados.
