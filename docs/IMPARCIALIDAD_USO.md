# Declaración y gestión de conflictos de interés

Acceso: **Mejora Continua → Imparcialidad**. Se elimina la entrada duplicada del menú lateral. La ruta directa `/improvement/impartiality` sigue disponible y mantiene seleccionado Mejora Continua como sección principal.

Si su perfil no permite gestionar Mejora Continua, esa página mantiene un botón **Abrir Imparcialidad** cuando tiene permiso de consulta de declaraciones. No concede acceso a la gestión general ni amplía los permisos de custodia.

El PNT-CIT-GEN-005 v4.1 suministrado integra declaración, evaluación y seguimiento en **REG-CIT-GEN-005-01**. Esta entrega sigue ese registro único; no crea un segundo formulario 005-02 para el mismo caso. Los documentos originales no se han modificado ni aprobado por esta implementación.

## Preparación y acceso restringido

El profesional debe tener perfil activo en Personal y Formación, cuenta activa vinculada, cargo y unidad completos. Se usan los datos de ese perfil, no un nombre escrito libremente para atribuir la declaración.

En Configuración hay dos grupos de permisos independientes:

- **Imparcialidad: declaraciones propias**: consulta, alta, edición de borradores e impresión de los casos propios. Inicialmente disponible para los roles conocidos del sistema.
- **Imparcialidad: custodia y revisión de todos los casos**: consulta/impresión global, registro por terceros, edición de borradores ajenos y evaluación/cierre. Inicialmente Administración, Calidad y Dirección. El acceso de auditoría a todos los expedientes debe autorizarse expresamente mediante consulta/impresión de este grupo, sin otorgar aprobación si no corresponde.

La anulación requiere Administración real y permiso de borrado de custodia, pero no borra físicamente información. Ningún permiso, tampoco Administración, permite evaluar o resolver el propio caso ni uno en el que el usuario figure implicado.

Los permisos se vuelven a comprobar en el servidor en cada operación. Se rechazan confirmaciones de cuentas inactivas, bloqueadas o con contraseña cambiada desde la apertura de la sesión.

## Crear y confirmar una declaración

1. Pulse **Nueva declaración** y seleccione el profesional (quien solo declara puede seleccionar su propio perfil).
2. Elija incorporación, anual o cambio sobrevenido; indique fecha no futura y próxima declaración, como máximo un año después.
3. Identifique el ámbito: validación, informe, proveedor, compra, docencia, investigación, publicación u otra actividad.
4. Marque si existe conflicto real, potencial o aparente y descríbalo. Si no existe, deje la casilla sin marcar y escriba una declaración negativa expresa, por ejemplo: «No identifico conflictos de interés en las actividades indicadas a fecha de esta declaración».
5. Identifique otras personas implicadas de QMS. Marque afectación a Calidad, Responsable Técnico o Jefatura si procede, aunque el cargo no esté reflejado por un rol informático.
6. Reconozca la veracidad y el deber de comunicar cambios inmediatamente, sin esperar al aniversario. Guarde el borrador con motivo de alta/edición.
7. Abra el borrador y pulse **Confirmar declaración** con su contraseña. Se fija la identificación del profesional y la constancia de confirmación; después no se sobrescribe.

Se evita confirmar dos declaraciones anuales de la misma persona y año; si cambia su situación, use **Cambio sobrevenido**. Una declaración nueva no extingue medidas anteriores. El panel muestra cobertura nominal del personal activo y próximas fechas; los históricos anteriores sin identidad verificada no se cuentan como declaraciones confirmadas del nuevo circuito.

La confirmación mediante contraseña no es una firma digital cualificada. El laboratorio debe decidir si esa constancia satisface su política o si requiere además PDF firmado. Si una persona autorizada registra la declaración de otra, es obligatorio referenciar el PDF nominal firmado: la contraseña del registrador no sustituye esa firma.

## Anexos firmados y evidencias sensibles

El Gestor Documental actual utiliza permisos por módulo, no por expediente o carpeta confidencial. No dé por supuesto que subir allí un PDF nominal lo hace visible solo al custodio del conflicto.

Para anexos sensibles se ofrece una referencia de **custodia institucional restringida**, sin cargar ni publicar el archivo en QMS. Complete código, edición, referencia recuperable del expediente en el repositorio, huella SHA-256 del archivo, responsable de aprobación/custodia y fecha. El repositorio debe tener los accesos, conservación y respaldo autorizados por el centro. No escriba contraseñas ni enlaces públicos.

El custodio debe comprobar el PDF, su firma nominal, aprobación, versión y huella. QMS valida el formato de esos metadatos y conserva su instantánea, pero no accede al repositorio, verifica la firma ni demuestra por sí mismo la autenticidad del archivo externo. La huella puede obtenerse con PowerShell:

```powershell
Get-FileHash -LiteralPath 'C:\ruta\documento-firmado.pdf' -Algorithm SHA256
```

La alternativa de vincular una versión vigente aprobada del Gestor Documental se conserva para documentación cuyos permisos sean adecuados o que no contenga detalles sensibles. Para una declaración ajena esa alternativa exige PDF. Elija una sola vía para la declaración firmada y para la resolución institucional.

## Evaluación independiente

El custodio autorizado abre una declaración confirmada y registra:

- Riesgo inicial nulo, bajo/menor o aparente, moderado o alto/relevante, con impacto y justificación.
- Riesgo residual previsto, diferenciado del que se comprobará después.
- Medida principal y resolución concreta: declaración simple, supervisión, abstención, retirada o escalado.
- Responsable activo, plazo de actuación y próxima revisión, como máximo anual.
- Justificación de la independencia y evidencias aprobadas o referencias de custodia restringida.

El riesgo moderado/alto no admite una declaración simple como única medida. El riesgo alto exige confirmar la retirada de la decisión afectada y referenciar resolución institucional independiente. También se exige esa resolución cuando afecta a responsables: se comprueban los roles Calidad/Dirección tanto al declarar como al evaluar; la afectación al Responsable Técnico/Jefatura no representada por esos roles debe marcarse expresamente.

Ejemplo: un profesional comunica colaboración con un proveedor. Otro responsable sin relación con el caso documenta riesgo moderado, supervisión independiente y abstención en selección, responsable, plazo y revisión. Si afecta al propio responsable de Calidad, debe resolver una autoridad institucional independiente y quedar referenciada su resolución.

Confirmar la evaluación requiere contraseña. La declaración y las evaluaciones anteriores no se modifican.

## Eficacia, cierre y medidas que continúan

Pulse **Comprobar eficacia y cerrar revisión** en la evaluación abierta. Indique comprobación concreta, evidencias y riesgo residual real. Para medidas distintas de declaración simple se exige evidencia de su implantación/eficacia. El riesgo residual moderado o alto no permite cerrar extinguiendo las medidas; el alto exige además retirada y resolución institucional documentadas.

Marque expresamente si las medidas siguen vigentes e indique su revisión futura, como máximo anual. **Cerrar la revisión no extingue las medidas**: se mantienen visibles y generan aviso de revisión vencida. Una evaluación posterior tampoco elimina medidas anteriores.

Para terminar una medida vigente, use **Finalizar expresamente la medida**: resolución independiente, nueva valoración residual nula/baja, motivo, evidencia y contraseña. Se conservan la decisión de mantenerla en el cierre original y la resolución posterior que la termina.

Ejemplo: se cierra la comprobación porque la supervisión funciona, pero continúa la abstención mientras exista la colaboración. Solo al finalizar la relación y comprobarlo se documenta expresamente la terminación de la medida.

Se pueden añadir nuevas evaluaciones al mismo caso después de cerrar la anterior. Los casos evaluados no se anulan para hacer desaparecer medidas: se documenta una nueva evaluación y su resolución. Administración puede anular borradores o declaraciones aún no evaluadas con motivo; en una declaración confirmada también debe ser independiente del caso.

## Consulta, históricos y PDF

Abra cada expediente para ver declaración, confirmación, personas implicadas, evaluaciones, evidencias, eficacia y medidas vigentes/finalizadas. El listado permite buscar por número, profesional o ámbito e incluir anulados.

Los permisos de impresión se comprueban antes de descargar PDF completos y listados filtrados. Los PDF usan el nombre del laboratorio configurado, código REG, identificador, estado, versión del modelo, revisión, emisión, paginación y huella; la huella del archivo se registra en auditoría. No son una certificación de conformidad ISO ni una firma digital.

Los registros del circuito anterior quedan en consulta y PDF histórico para quienes tienen custodia autorizada. No se inventan firma, riesgo, independencia ni eficacia retrospectivamente, ni se convierten automáticamente en nuevos expedientes aprobados.

La validación final de modelos, funciones de los decisores, política de firma, confidencialidad de repositorios, conservación y uso asistencial corresponde al laboratorio. No se envían avisos por correo automáticamente ni se modifican los permisos informáticos o las autorizaciones técnicas de los profesionales a partir de estas medidas.
