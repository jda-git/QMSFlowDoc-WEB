# QA técnico de contratos documentales de fuentes externas

31/10/2026. Modelo `FUE-TEC-1.0`, concordancia 1.26. Guía `FUENTES_EXTERNAS_INDICADORES_USO.md`. No es un importador, aceptación institucional ni cálculo de los indicadores.

## Implementación y alcance

Ruta protegida `/quality/indicator-sources`, desde concordancia, sin otra entrada lateral. Seis expedientes independientes para I-01/I-02/I-03/I-06/I-07/I-12, con guía técnica y campos para origen/formato, responsable/frecuencia, población/unidad/deduplicación, periodo/reloj, inclusiones/exclusiones, correspondencias, controles, componentes, privacidad/custodia y brechas. Conclusión explícita, siete contrastes inicialmente sin marcar, próxima revisión y evidencia documental fijada. Al reutilizar textos se limpian comprobaciones, conclusión y selección de evidencia.

Brechas pendientes se pueden conservar sin afirmar conciliación. La conciliación documental local requiere todos los contrastes y revisión no vencida; no autoriza importación ni certifica población/archivos. Cambio de modelo o evidencia/vigencia invalida actualidad sin reescribir historia. La consulta comprueba metadatos; al registrar se verifican los bytes de evidencia actual/aprobada/en vigor y se reconsulta antes de firmar.

Cada revisión se anexa con secuencia, anterior, guía/modelo/formulario/evidencia, motivo, usuario y firma REAL autenticados por HMAC. Retirada por admin contra definición activa, sin borrar ni reactivar versiones anteriores. Guardas ORM contra modificación/borrado y detección de alteración/borrado SQL mediante auditoría exacta. No crea resultados, indicadores, metas, actas, aprobaciones institucionales ni registros asistenciales. No consulta/copía narrativas de pacientes desde otros módulos.

Lectura Calidad+Documentos; firma con edición/aprobación de Calidad y contraseña. PDF con lectura/impresión de ambos y nueva verificación de permisos, fuente/historia y vigencia después de render; bytes exactos auditados antes de entregar. Fallo de auditoría, concurrencia o revocación impide entrega. Documento sin firma digital/cifrado/custodia definitiva automáticos.

## Pruebas

Primera tanda: 62 correctas y un fallo del auxiliar de prueba de código inválido, que buscaba la tarjeta inexistente antes de llamar al servicio. Corregida esa aserción para probar directamente el rechazo del servicio. No era un defecto de validación del código en producción.

Dirigidas finales: **68 superadas, 0 fallos/omisiones, 41 s** (`sources-final.trx`), incluyendo la concordancia existente. Validación de seis fuentes/unidades/componentes, doce campos, todas las comprobaciones y revisión, conclusiones/fechas inválidas, consulta vacía sin crear registros, seis historias, firma/revisión sin cambios nativos, retirada admin sin reactivación, evidencia/fechas/aprobador/huella, bytes/firma sin parciales, identidad/contraseña/permisos/rol falsificado/cuenta inactiva o bloqueada, ORM/SQL/borrado, concurrencia, revocación y fallo de auditoría PDF, huella exacta, historial de retiradas, privacidad, HTML y autorización de ruta.

Compilaciones: 0 errores; 10 advertencias heredadas de proyectos recompilados, ninguna nueva propia. Batería completa definitiva: **2159 superadas, 0 fallos/omisiones, 10 min 2 s** (`compliance-final.trx`), contadores TRX total/ejecutadas/correctas 2159 y fallidas/no ejecutadas 0. No se cambió código durante esa ejecución; solo documentación e inspecciones de fuentes/artefactos.

PDF de expediente con revisión (3 A4), expediente vacío (1 A4) y concordancia 1.26 (7 A4), renderizados e inspeccionados completos; texto legible, campos/historia/estado/evidencia diferenciados sin recortes ni solapamientos. Cabeceras/pies/paginación/texto y márgenes exteriores de las 11 páginas comprobados también programáticamente. Artefactos ficticios y resultados en `scratch/indicator-sources-qa`, ignorado por Git.

## Migración, datos y arranque

Copia SQLite consistente previa `before-source-contracts.db`, SHA-256 `EFD979D54FE6DDA7B1D51E4C85DA6028EE7F124579AFDBE3A8258459E3CDDFAA`. No copia ni regeneración de claves. Migración `20261031165650_AddIndicatorSourceContracts`: solo tabla `IndicatorSourceContractEntries`, índices y relaciones restrictivas de su secuencia/retirada.

Clon y base REAL: esquema y filas de las 140 tablas anteriores conservados, 141 actuales, nueva vacía; quick_check=ok y foreign_key_check sin variación. Modelo sin cambios pendientes. Conservación repetida después del arranque, correcta. No se crean registros de prueba, contratos firmados ni resultados reales.

Auditoría previa y posterior válida: 128 eventos, 35 históricos recuperados, checkpoint `48b42eb0-77aa-4f5a-a407-ceb1ad61fbad`. Clave/ancla mantienen metadatos anteriores (44 bytes, 24/07/2026 15:24:23; 14297 bytes, 27/10/2026 16:53:38); contenido no mostrado. No commit/push en esta fase.

Detenida solo la instancia validada del proyecto PID 26504. Reinicio mediante lanzador oculto PID 13532 y aplicación PID 3996, HTTPS7130, base y claves existentes. Login 200; nueva ruta y concordancia 302 al login sin sesión. Salida de error vacía; permanecen avisos heredados de recuperación histórica y certificado de desarrollo no confiable, cuya confianza no se cambia.

## MiniLIS aportado durante las pruebas

Examinados en lectura nueve PDF (una página cada uno) y dos CSV del paquete 4.9.1.0. Las diez huellas concuerdan con su índice; se distinguen los dos envíos para no mezclar documentos con manifiestos anteriores. El usuario confirma intervalos desde-hasta arbitrarios, no meses obligatorios. Las fichas de contratos no imponen mes natural; el futuro importador deberá conservar extremos/criterios de corte y tratar solapamientos/duplicados.

Análisis estructural separado en `CONCILIACION_MINILIS_4_9_1_PAQUETE.md`, sin copiar identidades/textos clínicos al documento ni importar observaciones. Se detectaron textos identificativos en Contexto de accesos pese a la etiqueta de ausencia de identificadores; los originales no se modifican ni se publican/importan en bruto. La lectura de CSV conserva filas/columnas/valores originales y separa recuentos estructurales de resultados clínicos. Ninguna huella ni conciliación de recuentos equivale a población institucional validada.

## Reservado al laboratorio y siguiente fase

Formalización/aceptación de fuentes y reglas, población/periodos completos, objetivos/reloj, deduplicación, observación primaria, independencia, responsables/frecuencia, metas/aprobación/entrada en vigor y custodia. Siguiente programación: recepción/control de paquetes MiniLIS por componentes y periodos arbitrarios, con minimización previa y sin inferir datos ausentes. No se considera ya implementada esa importación.
