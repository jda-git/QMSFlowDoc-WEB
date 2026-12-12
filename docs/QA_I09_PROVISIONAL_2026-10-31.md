# QA técnico I-09 provisional

31/10/2026. Regla `I09-TEC-1.0`, concordancia 1.24. Guía `COBERTURA_I09_PROVISIONAL_USO.md`. Especificación IND-CIT-EVAL-001 2.1 BORRADOR, no aprobación institucional. Comprobaciones reales y aceptación reservadas al laboratorio.

## Implementación

Ruta protegida `/staff/i09`, desde actividades críticas, sin otra entrada lateral. Cuenta actividades una vez, N de cobertura documental/real declarada frente a D requerido conocido; no personas / actividades ni compensación entre dotaciones. Requisito/fuente vigente, mínimo de cuentas distintas elegibles, titular y suplencia distinta si se exige; evidencia nominal y disponibilidad real separadas. Hereda controles de autorización/evaluación/identidad/duplicidad/última evaluación y caducidad UTC exacta. Evidencia documental con aprobador Guid.Empty ya no se considera vigente.

Activas con efecto no futuro siguen requeridas aunque tengan brechas; no se excluyen en la calculadora para mejorar tasa. Retiradas/futuras/sin efecto quedan pendientes, no desaparecen; no requerida solo si retirada/futura y decisión explícita contrastada/motivada. Sin maestro/casos contrastados, pertenencia/cobertura valoradas y requisito vigente se bloquea proporción. D=0 nunca 100%. Puede conservar pendientes sin activar controles en nombre del laboratorio. Cobertura real declarada no sobrepone evidencia nominal deficiente ni concede autorización clínica.

Fuente al instante ACTUAL, sin selector de reconstrucción histórica. Al guardar reconsulta, verifica bytes de evidencia propia/fuentes computables y vuelve a comprobar fuente/vigencia antes de conservar; al exportar revalida permisos y elegibilidad/historia tras render. El reloj solo no invalida datos idénticos, pero caducidad/cambio sí. Capturas inmutables con instante/reglas/entradas/contraste/resultado/evidencia/autor/firma real/motivo; no reinterpreta capturas anteriores. Guarda proyección técnica con metadatos profesionales y detalle nominal, no narrativas libres clínicas/HR de ámbito/seguimiento. Historia completa se enlaza mediante huellas; auditoría HMAC exacta y guardas ORM contra edición/borrado. No modifica Personal ni crea indicadores/metas/aprobaciones.

PDF previo e histórico con centro/instante/emisión/autor, reglas legibles, N/D/nominal/bloqueos, declaración/evidencia fijadas, pertenencia, dotación/titular/suplencia y detalle nominal profesional. No se recertifica disponibilidad/evidencia antigua, cifra ni firma digitalmente el PDF; los bytes exactos sí quedan auditados y su entrega se bloquea en concurrencia/caducidad/revocación/fallo de firma.

## Pruebas y revisión visual

Primera tanda: 48 superadas y 1 fallo de aserción de QA, que exigía no tener escapes Unicode en JSON interno válido además de en el PDF. Corregido el test para aplicar legibilidad sin escapes únicamente al texto del informe, conservando las comprobaciones de privacidad en JSON/PDF. No era un defecto del resultado ni del PDF. Se añade regresión explícita de reloj sin cambio de elegibilidad.

Dirigidas finales: **50 superadas, 0 fallos/omisiones, 59 s** (`i09-final.trx`). Motor: actividad una vez, contraste maestro/casos, nominal versus real sin valorar/no cubierta, mínimos/titular/suplente, suplencia opcional, doble perfil de cuenta, no compensación entre actividades, requisito no actual conservado en D, retirada con pertenencia pendiente/explícita, activa no excluible, efecto futuro, D=0 y duplicados. Integración: captura bloqueada/contrastada sin mutación nativa/indicador, cambios de competencia/historia, revisiones inválidas, retiro explícito, concurrencia, ORM/SQL/borrado, bytes/firma sin parciales, aprobador vacío, autenticación/contraseña/permisos Personal+Documentos, caducidad UTC exacta antes de guardar/durante PDF, reloj sin cambios, revocación/concurrencia/fallo de auditoría PDF, huella de bytes, privacidad, HTML y ruta protegida.

Compilación 0 errores, 10 advertencias heredadas de los proyectos recompilados, ninguna nueva propia. Batería completa definitiva: **2044 superadas, 0 fallos/omisiones, 13 min 41 s** (`compliance-final.trx`); contadores TRX contrastados: total/ejecutadas/correctas 2044, fallidas/no ejecutadas 0.

Revisión visual: 7 A4 de I-09 (consulta previa 3, captura guardada 4) y otros 7 A4 de concordancia 1.24 renderizados e inspeccionados. Reglas/bloqueos/cobertura nominal-real y fuente/contraste diferenciados; sin JSON técnico escapado en el informe, recortes ni solapamientos. Márgenes exteriores y cabeceras de las 14 páginas comprobados también programáticamente. Artefactos QA ficticios en `scratch/critical-i09-qa`, ignorado por Git.

## Migración y datos

Copia SQLite consistente `before-critical-i09.db`, SHA-256 `DDEB655969037FD3F537995B2A7FDFE02FB5FA473856DC372C09EAF0EC311CA7`, sin copiar ni regenerar claves. Migración `20261031113845_AddCriticalCoverageCalculations`: solo tabla `CriticalCoverageCalculations` e índice de captura. Clon y base REAL: esquema/filas de las 138 tablas anteriores conservados, 139 actuales, nueva vacía; quick_check=ok y foreign_key_check sin variación; modelo sin cambios pendientes. Conservación repetida después del arranque, correcta.

Auditoría real previa y posterior válida: 128 eventos, 35 históricos recuperados, checkpoint `48b42eb0-77aa-4f5a-a407-ceb1ad61fbad`. Clave/ancla mantienen metadatos anteriores (44 bytes, 24/07/2026 15:24:23; 14297 bytes, 27/10/2026 16:53:38), sin mostrar contenido. Web reiniciada con lanzador PID 16508, HTTPS7130: login 200; I-09 e inventario crítico 302 al login sin sesión. Arranque sin errores; conserva avisos heredados de recuperación histórica y certificado de desarrollo no confiable, cuya confianza no se ha cambiado. Sin capturas/aprobaciones reales de prueba ni commit/push en esta fase.

## Reservado al laboratorio

Maestro/población/alcances completos, criterios/evidencia primaria/identidades/dotación/suplencia, disponibilidad real al corte, interpretación/exclusiones/frecuencia/autoridad/independencia/configuración, metas, aprobación/entrada en vigor y custodia. Las pruebas técnicas no ejecutan ni dan por realizadas esas comprobaciones institucionales.
