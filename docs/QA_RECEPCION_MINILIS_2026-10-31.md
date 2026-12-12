# QA técnico de recepción MiniLIS

31/10/2026. Lector `MLIS-REC-1.0`, formato 4.9.1.0, concordancia 1.27. Guía `RECEPCION_MINILIS_USO.md`. No es importación de filas clínicas ni aceptación institucional de indicadores.

## Implementación

Ruta protegida `/quality/minilis-packages`, desde Fuentes externas, sin duplicar menú lateral. Selección de once ficheros del mismo paquete, con sufijos locales de descarga admitidos y nombres canónicos cerrados. No ZIP ni rutas aportadas por archivos. Intervalo arbitrario desde-hasta leído del índice, sin forzar meses ni cambiar extremos. Versión/generación/periodos/manifiesto inequívocos, diez huellas cotejadas y huella propia de índice/conjunto.

Vista previa tipada: once métricas declaradas con unidades/estados/numerador/denominador/completados/abiertos/mediana/P90, sin recalcular TAT ni valores institucionales. Cero, sin datos, sin completados y sin denominador son distintos. Recuentos/redondeos incoherentes, P90 inferior a mediana, estructura CSV/fechas/claves duplicadas y formatos desconocidos se rechazan. Diferencias de actividad, hitos incoherentes, UTC solo declarado por cabecera y borradores se conservan como brechas; no se corrigen ni se ocultan.

Solo huellas y agregados salen del lector. No se guardan originales, claves/filas de muestra, paneles de las filas, actores, entidades o contextos de accesos; el recibo no certifica anonimización. La custodia bruta sigue bloqueada/no habilitada incluso si no se detectan marcas. No modifica indicadores, metas, métodos, roles, competencias, NC/CAPA o continuidad.

Ticket privado ligado a cuenta/circuito, instantánea del servidor y caducidad 15 minutos; cambios aportados por el llamante no sustituyen los datos que se firman. Otra lectura, fallo de lectura, descarte o actualización invalida la anterior. Firma con contraseña/motivo, permisos actuales Calidad edición + Documentos lectura, no aprobación institucional. HMAC exacto y guarda ORM, recibo de solo anexado. Mismo paquete/lector no se duplica; distinto envío o lector puede conservarse por separado. Fechas solapadas se advierten, no se suman ni reemplazan.

PDF de vista previa/histórico con alcance del lector FIJADO, fuente/huellas/cifras/brechas y firma REAL cuando exista; revalidación de permisos/historial y ticket tras render, auditoría de bytes antes de entrega. Revocación, caducidad, concurrencia o fallo de auditoría impide entregar. No incorpora firma digital/cifrado/custodia definitiva de originales.

## Dependencia y límites

PdfPig 0.1.16 fijado en Web, verificado en [NuGet oficial](https://www.nuget.org/packages/PdfPig/0.1.16) y documentación del mantenedor. Se usa extracción de orden de contenido, no `page.Text` sin orden, sin OCR ni ejecución de acciones/documentos. Consulta `dotnet list ... package --vulnerable --include-transitive`: sin paquetes vulnerables señalados en los orígenes actuales; no equivale a auditoría completa o garantía futura.

Límites de entrada: 4 MiB/fichero, 20 MiB/conjunto, 20 páginas y 300.000 caracteres extraídos/PDF, 50.000 filas/CSV, 8192 caracteres/campo, profundidad de parser 128 y una lectura simultánea por proceso. No son aislamiento fuerte de proceso ni antivirus; persisten límites del motor ante entradas hostiles. Cuenta activa/autenticada y permisos vigentes antes/después de lectura. Errores de origen no reproducen la fila ni detalles técnicos.

## Pruebas dirigidas y paquete aportado

Primera tanda: **51 correctas, 0 fallos/omisiones, 35 s** (`minilis-targeted.trx`). Se añadieron después regresiones de versión exacta/ambigua, caducidad durante impresión, lectura fallida que invalida ticket, actividad fraccionaria y proporción no nula sin denominador.

Dirigidas definitivas: **68 correctas, 0 fallos/omisiones, 23 s**, incluyendo las once de concordancia (`minilis-final.trx`). Fechas no mensuales, once ficheros, renombrado local sin cambiar identidad, duplicados/tamaños/rutas, versión/manifiesto/huellas/periodos, estados/redondeo/unidades, CSV con comillas/multilínea, claves/fechas, contexto sin reproducción, marcadores en minúscula sin certificar anonimato, brechas de tiempos/recuentos. Lectura real de PDF generado con el lector de producción, no solo dobles de prueba.

Integración: lectura sin efectos, vista previa privada sin escrituras, recibo inmutable sin cambios nativos, intento de alterar la copia del llamante sin cambiar la instantánea del servidor, duplicados/solapamientos, ticket expirado/sustituido/descartado y entre cuentas, contraseña/firma sin parciales, permisos/autenticación/solo lectura, ORM/SQL/borrado, historial concurrente, impresión revocada/expirada/concurrente/fallo de auditoría, huella de PDF, HTML y autorización de ruta.

Prueba independiente en memoria con el paquete aportado: once archivos, diez huellas coincidentes, periodo 30/09/2026 a 31/10/2026 y generación UTC 31/10/2026 17:06. Huella de conjunto `0CDC2101F437F39B0FF00F840B5859EFE5A536F471DFE4806B37D5D44E9991AD`. Agregados coinciden con inspección independiente: siete filas/claves, cinco adquisiciones, ninguna validación, doce relaciones muestra-panel; 291 accesos, 260 contextos no vacíos y siete con marcas identificativas; diecinueve fechas sin sufijo de zona. No se reproducen valores identificativos ni se conserva ese paquete/recibo en la base real. El probe de QA está en scratch ignorado, no es herramienta de producción.

Compilaciones sin errores; diez advertencias heredadas en recompilación de proyectos, ninguna propia nueva. No se afirma que desaparezcan las advertencias históricas de la solución.

## PDF

La inspección inicial detectó saltos que dejaban dos páginas casi vacías. Agrupadas cifras por unidad y compactada la lista de huellas, sin cambiar datos, letra ni plantilla común. Versión final: cuatro A4 de vista previa y cuatro de recibo, más siete de concordancia 1.27, renderizadas e inspeccionadas completas. Datos/ausencias/firma/alcance/huellas/brechas legibles sin recortes ni solapamientos. Comprobaciones adicionales de texto/cabecera/pie/paginación/márgenes y ausencia de marcadores privados de origen en las quince páginas. Artefactos QA ficticios en `scratch/minilis-receipts-qa`, ignorado por Git.

## Migración y preservación

Copia SQLite consistente `before-minilis-receipts.db`, SHA-256 `6B9A2625A7A05ECF6055155356443A154DF9789DB5B1022F8EE897B37D7E528D`. Sin copiar/regenerar claves. Migración `20261031174754_AddMiniLisPackageReceipts`: solo tabla `MiniLisPackageReceipts`, índice de periodo e identidad única paquete/versión de lector. Clon: esquema y filas de las 141 tablas anteriores conservados, 142 actuales, nueva vacía; quick_check=ok y foreign_key_check sin variación. Modelo sin cambios pendientes.

Auditoría real previa válida: 128 eventos, 35 históricos recuperados, checkpoint `48b42eb0-77aa-4f5a-a407-ceb1ad61fbad`. Clave/ancla conservan metadatos anteriores (44 bytes, 24/07/2026 15:24:23; 14297 bytes, 27/10/2026 16:53:38), sin mostrar contenido.

## Regresión y despliegue final

Batería completa definitiva: **2216 correctas, 0 fallos/omisiones, 9 min 18 s**, `compliance-final.trx`. Contadores TRX contrastados: total/ejecutadas/correctas 2216, fallidas/no ejecutadas 0. No se cambió código durante la ejecución; solo documentación e inspecciones de artefactos.

Migración REAL aplicada: esquema y filas de las 141 tablas anteriores conservados, 142 actuales y `MiniLisPackageReceipts` vacía. quick_check=ok y foreign_key_check sin variación; conservación repetida después del arranque, correcta. No se han firmado recibos ni creado resultados reales de prueba del paquete aportado.

Se detuvo solo la instancia validada PID 3996. Reinicio con lanzador oculto PID 20472 y aplicación PID 3460, HTTPS7130, base y claves existentes. Login 200; `/quality/minilis-packages` y `/quality/indicator-sources` redirigen 302 al login sin sesión. Salida de error vacía; permanecen avisos heredados de recuperación histórica y certificado de desarrollo no confiable, cuya confianza no se ha cambiado.

Auditoría posterior válida: 128 eventos, 35 históricos recuperados, mismo checkpoint. Clave/ancla mantienen sus metadatos previos, contenido no mostrado. Renderizados finales después de la batería y comprobaciones de texto/cabecera/pie/márgenes repetidas, correctas. Sin commit ni push en esta fase.

## Reservado al laboratorio y siguiente paso

Validación de población/cohorte/unidad, reglas/componentes, relojes/objetivos/cortes, fuentes primarias, minimización y custodia de originales, responsables/frecuencia, metas, aprobación/entrada en vigor y aceptación. Siguiente programación: conciliación/importación separada por indicador contra contratos y evidencia controlados; no activarla desde un mero recibo técnico ni inventar datos ausentes. Pruebas técnicas no son esas comprobaciones reales ni certificación ISO.
