# Instalador autónomo de QMSFlowDoc para Windows x64

## Antes de instalar

- Es un alta inicial, no un actualizador ni una migración automática. No instala, reinicia ni cambia MiniLIS. No modifica el puerto 443, DNS, directivas de dominio ni certificados de otros programas.
- Windows 10 Pro 22H2 x64 se admite como **piloto temporal** del instalador. Compruebe ESU vigente y parches de Windows con Informática. Esto no convierte Windows 10 Pro en un destino oficialmente soportado por .NET 10. Para producción planifique el traslado a Windows con soporte y valide el piloto con datos ficticios primero.
- Se necesitan una cuenta de administrador de Windows, NTFS local con EFS habilitado, espacio de disco, un puerto disponible y una carpeta NTFS de custodia separada. No hacen falta SDK, IIS ni SQL Server. Puede ser necesario habilitar EFS de acuerdo con la política de la organización; el instalador no altera esa política.
- Copie el Setup solo desde una fuente interna autorizada y verifique su SHA-256 por un canal confiable. La edición de prueba no está firmada con un certificado de firma de código de la organización.

## Alta

1. En **Servidor**, ejecute `QMSFlowDoc-Setup-win-x64.exe`. Conserve la dirección actual de MiniLIS, `https://servidor`.
2. Indique el nombre que usarán los clientes de QMS. Preferible: nombre DNS propio que resuelva a la misma máquina y un certificado para ese nombre. Si se usa el nombre `servidor`, marque que lo comparte con MiniLIS; QMS escucha exclusivamente HTTPS pero no envía HSTS para ese nombre compartido. Los puertos separan las escuchas, no las cookies por nombre de host.
3. Elija el puerto. Se propone 7130 si está libre; **Buscar libre** ofrece otro si es preciso. El instalador comprueba el puerto antes de registrar el servicio y valida la escucha real. No use el puerto de MiniLIS.
4. Indique usuario, nombre, correo y contraseña del primer administrador de QMS. La contraseña inicial pasa al proceso local por entrada estándar y se almacena únicamente como hash de Identity. No se incluye en parámetros de proceso, configuración ni registros.
5. Seleccione un PFX institucional, con su clave privada, EKU de autenticación de servidor y SAN para el nombre elegido. Si se deja vacío, el instalador genera un certificado HTTPS propio y exporta solo su parte pública, `QMS-HTTPS-publico.cer`. Con un certificado autofirmado, Informática debe establecer la confianza en los clientes autorizados tras comprobar la huella SHA-256. No continúe ante avisos de certificado y no reutilice automáticamente el de MiniLIS. Si un PFX institucional exportado con AES no se puede importar en Windows 10, pida a Informática una exportación compatible; el PFX de recuperación EFS generado por el instalador usa AES-256 y está previsto para el equipo Windows 11 de recuperación.
6. Elija el destino de custodia. Introduzca y confirme una contraseña de al menos 16 caracteres para el PFX EFS. No use la contraseña de QMS. Separe esta contraseña del PFX y del destino de copias; guárdela en el gestor de secretos autorizado.
7. Pulse **Instalar QMS**. Se crea el servicio `QMSFlowDocWeb`, con cuenta virtual propia y arranque automático retrasado. Antes de habilitar la regla entrante para red local (perfil privado o dominio), el instalador exige que la primera copia esté cifrada y que QMS responda localmente con el certificado esperado.
8. Desde otro PC autorizado, compruebe MiniLIS y la URL que muestra el instalador. En QMS compruebe el inicio de sesión, las pantallas, una copia y el acceso después de reiniciar el servidor en una ventana autorizada.

Archivos del programa y herramienta de recuperación: `%ProgramFiles%\QMSFlowDoc Server`. Datos, configuración y secretos de la instancia: `%ProgramData%\QMSFlowDoc-Web`. La cuenta del servicio no recibe permisos de escritura en los binarios ni sobre la clave HMAC. Las claves de sesión se crean bajo la cuenta de servicio y se protegen con DPAPI. El instalador rechaza directorios o servicios de QMS ya existentes para evitar sobreescrituras.

## Custodia, copia y traslado

La custodia contiene **`audit-hmac.key`**, **`recuperacion-EFS.pfx`** y el certificado HTTPS público. La HMAC autentica la auditoría y los manifiestos; **no descifra** los archivos. El PFX permite a una cuenta de recuperación abrir las copias EFS que tengan ese certificado asignado. El instalador no deja la clave privada de recuperación en la instancia: añade su certificado público a cada archivo cifrado y comprueba la huella antes de publicar el conjunto.

1. Traslade los secretos a custodia protegida, fuera del equipo y en una ubicación distinta de las copias. No los envíe por correo ni suba a Git. No pierda la contraseña del PFX. Si cambia la clave HMAC, conserve las anteriores para las copias históricas.
2. La primera copia está en `%ProgramData%\QMSFlowDoc-Web\Backups\RecoverySets`. **El mismo disco no protege de su pérdida.** Configure una réplica separada aprobada que conserve EFS (por ejemplo un traslado EFS RAW entre volúmenes NTFS con `robocopy /E /EFSRAW` y permisos apropiados). No dé por hecho que un ZIP, pendrive no NTFS o copia normal conserva el cifrado y los destinatarios.
3. Antes de retirar Servidor, haga una prueba en otro Windows con EFS y un conjunto ficticio. Importe `recuperacion-EFS.pfx` en el almacén personal de la cuenta que va a restaurar. Otorgue acceso NTFS solo a esa cuenta. Compruebe que puede leer los archivos EFS y verifique la copia con la herramienta autónoma incluida en la subcarpeta `recovery`:

   ```powershell
   $env:AuditIntegrity__KeyPath = 'D:\CustodiaQMS\audit-hmac.key'
   & 'C:\Program Files\QMSFlowDoc Server\recovery\QMSFlowDoc.RecoveryTool.exe' verify --set 'D:\Prueba\RecoverySets\CONJUNTO'
   ```

4. No reemplace una base abierta. Para el traslado real, detenga QMS, tome una copia final, autentíquela, restaure base **y** documentos en la nueva instancia con la herramienta, configure las claves HMAC del origen (y el anclaje externo si existe), y verifique auditoría y documentos antes de habilitar usuarios. No copie contraseñas TLS protegidas por DPAPI: configure HTTPS de nuevo y deje regenerar las claves de sesión. Conserve el equipo original hasta cerrar la prueba de recuperación.

Si falla el alta, se intenta retirar únicamente el servicio y la regla de esa ejecución, conservando archivos protegidos de diagnóstico. No borre ni renombre una instalación que ya contenga datos reales. Consulte el registro de instalación y el Visor de eventos de Windows. Para retirar solo el servicio, use Servicios de Windows y un administrador autorizado; las carpetas de datos y custodia deben preservarse.

## Construcción

Con SDK oficial 10.0.404 (solo en el equipo de compilación), ejecute:

```powershell
& '.\tools\QMSFlowDoc.ServerSetup\Build-ServerSetup.ps1' -Dotnet 'C:\ruta\dotnet.exe'
```

El generador publica las aplicaciones en Release autónomo para `win-x64`, comprime el contenido y lo incorpora en un único ejecutable. El perfil de instalador usa .NET y EF Core 10.0.15; la configuración habitual de desarrollo no se sustituye. Verifique que el paquete no contiene bases, claves, certificados privados ni configuración de un equipo.
