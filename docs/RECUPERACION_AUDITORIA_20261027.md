# Recuperación autorizada de auditoría — 27/10/2026

## Resultado y alcance

Se reparó el bloqueo de arranque producido por una bifurcación histórica de auditoría, con autorización expresa del titular en el chat («si autorizo»). La base utilizada es `C:\Users\JOSEA\Documents\QMS\QMS\qmsflowdoc_web.db`.

- Se conservan exactamente los 35 eventos originales: todos sus campos, fechas, identificadores y HMAC, sin recalcularlos ni sustituirlos.
- Se añade un evento `AUDIT_CHAIN_RECOVERY`, con motivo, referencia de autorización y huellas de la evidencia. Resultado tras mantenimiento: 36 eventos verificables.
- Se conserva expresamente la incidencia histórica: un punto de bifurcación. No se presenta el historial original como una cadena lineal sin incidencias.
- Recuperación de la base real: `48b42eb0-77aa-4f5a-a407-ceb1ad61fbad`.
- Migración aditiva: `20261027154918_AddAuthenticatedAuditSequence`. Solo crea `AuditChainLinks`; no modifica `AuditLogs`.
- La comparación independiente de todas las tablas anteriores no detectó cambios, exceptuando el evento nuevo y el registro de migración.

## Causa y corrección

Dos visualizaciones casi simultáneas se guardaron en un orden diferente al de sus fechas. El escritor anterior elegía el predecesor por fecha máxima, mientras el verificador ordenaba cronológicamente. La siguiente impresión enlazó con un nodo que ya tenía sucesor, creando una rama. Todos los HMAC individuales originales verificaban con la clave existente y el mismo problema estaba en la copia previa a la actualización documental.

Las nuevas escrituras utilizan una secuencia de persistencia independiente de la fecha real del evento. Se reserva la escritura de SQLite antes de consultar la cola y se guardan el evento y su enlace autenticado dentro de la misma transacción. Esto serializa también escritores de procesos independientes. No se reescriben fechas para forzar un orden aparente.

Cada enlace autentica mediante HMAC-SHA256 su secuencia, evento, contenido estructurado, HMAC original y enlaces anteriores. El resumen estructurado evita ambigüedades de los separadores del formato antiguo. La aplicación con clave no permite editar o eliminar eventos ni introducir enlaces manualmente; el acceso sin clave no puede anexar eventos a una base protegida.

## Evidencias que deben conservarse

1. Copia consistente previa, creada antes de la migración de auditoría:
   `C:\Users\JOSEA\Documents\QMS Flow DOC WEB\scratch\audit-repair-qa\original-before-repair.db`.
2. SHA-256 de esa copia:
   `e506ef79fca8f701eab14442b9b90c28a9ba882f01eb057290e3ed6c4df93988`.
3. Manifiesto externo autenticado de la base real:
   `C:\ProgramData\QMSFlowDoc\Secrets\audit-recovery-anchor.json`.
4. Clave HMAC existente, sin cambiar:
   `C:\ProgramData\QMSFlowDoc\Secrets\audit-hmac.key`.
5. Código actualizado, migración, esta nota y resultados de pruebas.

El manifiesto contiene el inventario exacto de los originales, sus predecesores auténticos, resumen del contenido, cola recuperada, huella de la copia, motivo y autorización; su autenticidad se comprueba con la clave externa. No contiene la clave.

`scratch` es un directorio local excluido de Git, no un archivo institucional de conservación. El responsable debe custodiar una copia de la evidencia original en su repositorio seguro de incidentes. La base/copia puede contener información sensible. No subirla a GitHub. El manifiesto y las claves requieren respaldo protegido y separado del conjunto ordinario de recuperación, con acceso controlado; no publicar secretos ni incluirlos en el repositorio.

## Clave y permisos

No se ha regenerado ni mostrado la clave. Se detectó lectura de la clave por el grupo local Usuarios y se corrigieron las ACL de la carpeta `Secrets` y del archivo HMAC: acceso limitado a `JOSEA`, Administradores y SYSTEM. El nuevo manifiesto hereda los mismos accesos restringidos.

En otro servidor, conceder únicamente los permisos necesarios a la identidad real del servicio. El proceso necesita leer la clave y el manifiesto. No abrir permisos a Todos/Usuarios para resolver un error. Administradores o quien posea la clave pueden producir HMAC: este mecanismo no equivale a una firma digital con no repudio frente al administrador del servidor.

No borrar ni reemplazar la clave para resolver un arranque. En una rotación planificada, la primera línea Base64 es la clave de firma y las siguientes permiten verificar firmas antiguas. Deben conservarse las claves anteriores mientras haya registros, manifiestos o copias dependientes de ellas, conforme a la política del centro. La rotación y su respaldo deben probarse antes del cambio real.

## Verificación de mantenimiento

Con la web detenida, desde la raíz del proyecto y con `AuditIntegrity__KeyPath` configurado:

```powershell
dotnet build tools\QMSFlowDoc.AuditMaintenance\QMSFlowDoc.AuditMaintenance.csproj
dotnet tools\QMSFlowDoc.AuditMaintenance\bin\Debug\net9.0\QMSFlowDoc.AuditMaintenance.dll verify --database "C:\Users\JOSEA\Documents\QMS\QMS\qmsflowdoc_web.db"
```

`verify` abre la base en modo solo lectura y no introduce eventos. El manifiesto se busca por defecto junto al archivo HMAC; puede fijarse su ruta con `--anchor` en la herramienta o `AuditIntegrity:RecoveryAnchorPath` en la aplicación. La comprobación incluye una lectura transaccional consistente de eventos y enlaces.

`recover` es excepcional, no un comando para ejecutar en cada arranque. Requiere copia previa coincidente, recuento autorizado, motivo, autorización, HMAC válidos y grafo conectado con raíz única. Rechaza una recuperación ya existente, eventos manipulados o una cadena lineal que no necesita este procedimiento. No hay ruta HTTP de reparación y el arranque nunca regulariza automáticamente un historial roto.

## Restauración e interrupciones

- Restaurar la base con su manifiesto compatible y las claves históricas correspondientes, mediante un procedimiento controlado. Conservar todas las evidencias previas.
- Restaurar una base anterior a esta recuperación manteniendo el manifiesto nuevo bloquea el arranque: el desacuerdo no se oculta. No borrar el manifiesto para evitarlo; diagnosticar y autorizar la restauración correcta.
- La publicación externa y la transacción SQLite no forman una transacción distribuida. Si se interrumpe la operación entre ambas, el sistema falla de forma cerrada. Preservar base, copia, manifiesto y archivo `.pending-*` si existe; revisar cuál fue el último paso antes de reconciliar manualmente. No sobrescribir ni repetir a ciegas.
- Si los enlaces quedaron confirmados pero faltó el evento final de recuperación, la evidencia externa sigue existiendo. Debe comprobarse el estado y completar su constancia mediante una intervención controlada, no rehacer los originales.
- No ejecutar una versión antigua del servidor o herramientas que escriban directamente en esta base.

## Límites de la protección

El manifiesto externo fija los 35 originales recuperados. No es un anclaje externo continuo de toda escritura posterior: la supresión de una cola completa añadida después de ese punto puede no detectarse si se suprimen también sus enlaces. Para cubrir esa amenaza hacen falta checkpoints periódicos en un sistema externo de confianza o almacenamiento inmutable y conciliación con respaldos. El acceso administrativo al disco y a la clave tampoco se resuelve solo con HMAC.

La verificación protege los registros auditados; no certifica el contenido completo de todas las tablas ni que toda acción de negocio haya generado un evento. `PRAGMA quick_check = ok` solo acredita coherencia estructural SQLite. Esta reparación no implica conformidad ISO 15189 automática: requiere validación y aceptación del laboratorio, gestión de incidentes, retención y pruebas de recuperación.

## Validación ejecutada

- 255 pruebas de cumplimiento/regresión correctas, incluidas 27 de recuperación, preservación, manipulación, claves, interrupciones y concurrencia.
- Ensayo adicional con cuatro procesos independientes: 40 eventos ficticios, secuencia verificable sin bifurcaciones.
- Ensayo completo sobre copia real antes de migrar la base activa; 35 originales idénticos y un evento de recuperación.
- Comparación independiente de originales y tablas anteriores tras reparación real; `quick_check = ok`; verificación criptográfica correcta tras recargar las claves/manifiesto.
- Web HTTPS reiniciada; `/login` responde 200 y `/audit` y `/documents/reviews` redirigen al login sin sesión (302). El arranque deja una advertencia explícita de recuperación histórica.

El certificado HTTPS de desarrollo sigue sin ser de confianza en el equipo; es independiente de la auditoría y no se ha desactivado HTTPS. Para producción se necesita un certificado válido y una configuración de servidor apropiada.
