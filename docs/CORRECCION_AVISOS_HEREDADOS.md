# Corrección de avisos heredados — web

## Alcance

Revisión técnica de noviembre de 2026. No cambia metas, definiciones de indicadores, aprobaciones institucionales ni registros clínicos. No constituye por sí sola una validación de uso ni una declaración de conformidad ISO 15189.

## Datos y auditoría atómicos

Las altas de programas, inscripciones y rondas EQA (incluidas sus muestras), y la concesión de autorizaciones de personal, encolan la modificación y su evento de auditoría antes de guardar. Se utiliza una sola unidad de persistencia protegida por la transacción del contexto. Si la firma HMAC falla, no debe quedar ni el registro de negocio ni una auditoría parcial.

No se sustituye HMAC por hashes sin clave, no se ignoran errores de integridad y no se cambia ninguna clave real. Las pruebas simulan fallos con claves ficticias en SQLite en memoria.

## Archivo e históricos

Se han alineado los filtros operativos de relaciones obligatorias con los de sus maestros archivados: documentos, equipos, reactivos y proveedores. Una consulta operativa no debe devolver resultados distintos simplemente por incluir la navegación al maestro.

Los servicios de consulta histórica conservan explícitamente sus registros, incluso cuando el maestro se archiva:

- Copias controladas y sus revisiones.
- Lecturas documentales y sus acciones, conservando el filtro por lector o gestor.
- Revisiones documentales y sus acciones.
- Expedientes e informes históricos de equipamiento.
- Movimientos de inventario e informes correspondientes.
- Evaluaciones históricas de proveedores.

Esta consulta no elimina los controles de acceso. Tampoco habilita documentos archivados para nuevas asignaciones, aprobaciones o emisión de copias, ni reincorpora equipos, reactivos o proveedores a la selección operativa.

Una persona con permiso de lectura del registro de copias puede consultar dicho registro; no es necesario ser su custodio para leerlo. Los permisos de emisión, custodia y modificación son controles distintos y se conservan.

## Avisos de compilación

- Los ayudantes que sólo encolan auditoría devuelven una tarea completada sin simular E/S asíncrona.
- Las pruebas de manipulación SQL utilizan sentencias constantes para cada columna permitida; los valores siguen parametrizados.
- La construcción de `UserManager` de las pruebas proporciona un `IServiceProvider` no nulo.
- El uso de DPAPI verifica explícitamente Windows. No se añade una alternativa de claves efímeras ni almacenamiento sin protección.
- El mensaje de error de inicio de DataProtection refleja el comportamiento real: si no se puede utilizar el almacén persistente protegido, se cancela el arranque.

## Avisos que no se deben ocultar

El certificado HTTPS local de desarrollo puede seguir sin ser de confianza. Debe gestionarse expresamente en el equipo o reemplazarse por el certificado de despliegue; no se ha modificado la confianza del sistema.

La advertencia del anclaje externo de recuperación histórica se mantiene: documenta un incidente anterior y no se elimina para presentar un historial artificialmente limpio.

El antiguo cliente de escritorio y sus herramientas de empaquetado son un alcance separado. La comprobación de toda la solución detectó avisos propios de ese cliente y errores de copia de `apphost.exe` en una reconstrucción sin restauración. No deben confundirse con el resultado de compilación y pruebas del proyecto web.

## Comprobaciones

Las pruebas de regresión incluyen fallo y éxito de las cuatro altas auditadas; igualdad de consultas operativas con/sin navegación; conservación del historial de reactivos, proveedores, copias, lecturas, revisiones y expedientes de equipo; y controles de autenticación y de selección de fuentes archivadas.

La comprobación EF no requiere una nueva migración. Antes del despliegue se conserva una copia SQLite consistente, se verifica la auditoría real y se comparan las huellas del esquema y de todas las tablas después del reinicio. No se introducen registros ficticios en la base real.

### Resultado del 01/11/2026

- Compilación de la web y del proyecto de pruebas: **0 advertencias y 0 errores**.
- Regresión completa: **2.322 pruebas superadas, 0 fallos y 0 omitidas** (9 min 6 s).
- Comprobación EF: sin cambios pendientes respecto a la última migración.
- Base real: las huellas del esquema y de las **143 tablas** coinciden con las previas al cambio; `quick_check` correcto y comprobación de claves foráneas sin diferencias.
- Auditoría real: **133 eventos**, verificación válida; se conservan los **35 eventos históricos recuperados** y su anclaje externo.
- Metadatos de la clave HMAC y del anclaje de recuperación: sin cambios.
- Web reiniciada en `https://localhost:7130`; `/login` responde 200. `/audit`, `/quality/manual-indicators` y `/quality/minilis-packages` responden 302 al login sin sesión.
- Sin avisos EF10622 ni errores críticos de arranque; salida de errores vacía. Permanecen únicamente las advertencias conocidas del certificado local y de la recuperación histórica.

Las trazas y la copia de seguridad de esta fase están en `scratch/inherited-warnings-fix-qa`, excluido de Git. No se ha realizado commit ni subida en esta fase.
