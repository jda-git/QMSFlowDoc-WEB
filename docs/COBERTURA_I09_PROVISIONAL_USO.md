# I-09: cobertura crítica provisional

31/10/2026. Regla técnica `I09-TEC-1.0`, basada en IND-CIT-EVAL-001 2.1 BORRADOR aportado como especificación. No es aprobación institucional ni autorización clínica. Las comprobaciones reales y aceptación siguen reservadas al laboratorio.

## Acceso

Personal y Formación → actividades técnicas críticas → **I-09 · cobertura crítica provisional** (`/staff/i09`). No se duplica el menú lateral. El inventario y sus PDF siguen siendo la fuente de detalle; la calculadora no los modifica.

Se exige autenticación y lectura vigente de Personal (`Staff`) y Documentos, no un permiso de Calidad sustitutivo de Personal. Conservar exige edición+aprobación de Personal, lectura de Documentos, contraseña actual, motivo y evidencia aprobada/actual/en vigor con bytes verificados. Imprimir exige lectura e impresión de ambos apartados y vuelve a comprobarlos después de renderizar. El permiso de aprobación no convierte la captura en indicador institucional aprobado.

## Corte y fuentes

La consulta lee el instante UTC **actual** de Personal y el día civil Madrid de requisitos. No hay un selector que reconstruya un corte histórico a partir de tablas actuales editables. Al guardar se reconsulta/recalcula, se verifican las evidencias y se vuelve a contrastar la fuente/vigencia antes de conservar. Cambios, caducidades o pérdida de permisos obligan a actualizar. Los PDF históricos reproducen las entradas/resultados fijados, sin recertificar la situación actual.

Se utilizan los controles nominales del inventario: perfiles/cuentas activos, autorización vigente con otorgante/fechas inequívocos, competencias explícitas activas, última evaluación positiva vigente con evaluador localizado y sin empates/contradicciones. No reutiliza una evaluación antigua favorable ante una posterior negativa. La caducidad se comprueba en el instante UTC exacto, no se alarga hasta fin del día. Las versiones documentales con aprobador vacío tampoco se consideran vigentes.

No se copian narrativas clínicas/HR libres de ámbito o seguimiento al cálculo: se conserva una proyección técnica con IDs, nombres profesionales, estados, fechas y detalle de evidencia nominal. La historia completa participa mediante huella para detectar cambios. No introducir pacientes en los motivos/declaraciones.

## Fórmula y separación nominal/real

- D: actividades requeridas conocidas al corte, **cada actividad una sola vez**. Nunca número de personas dividido entre actividades.
- N: actividades de D con requisito actual, mínimo de cuentas distintas elegibles, titular elegible y suplente distinto/elegible si se exige, fuente contrastada y cobertura REAL declarada al corte.
- La suficiencia **nominal** se muestra aparte: no demuestra turno, presencia o disponibilidad real. «Cubierta» declarado no sustituye autorización/competencia ni subsana una dotación insuficiente.
- Una actividad sobredotada no compensa otra descubierta. Una cuenta con perfiles favorables duplicados no infla cobertura. Con suplencia no exigida no se inventa ese requisito, pero siguen exigiéndose titular y mínimo declarados.
- Proporción N/D ×100, dos decimales, siempre **provisional** sobre el inventario conocido. D=0 no es 100% ni cero conforme.

Ejemplo: dos actividades requeridas, una con titular y suplente elegibles y cobertura real contrastada, otra sin suplente elegible: N=1, D=2, 50% provisional si no hay bloqueos del conjunto. Tener cinco candidatos para la primera no cambia ese 50%. Si la cobertura real de la primera no se ha valorado, se bloquea la proporción en lugar de inferir presencia desde la plantilla.

## Pertenencia al maestro

Las activas con efecto no futuro nacen como requeridas, incluso con brechas. No pueden marcarse «no requerida» en esta calculadora para mejorar la tasa. Si hubo un alta errónea, corregir/retirar el inventario mediante su circuito autorizado y evidencia, conservando historia.

Retiradas, futuras o sin fecha de efecto no desaparecen automáticamente: quedan con pertenencia pendiente. Solo las retiradas o con efecto futuro pueden declararse expresamente no requeridas, con motivo, evidencia y contraste del maestro/caso. No se homologa por ello una exclusión institucional. Si se mantiene como requerida una retirada/no actual, la fuente queda pendiente y no se muestra porcentaje favorable. Las filas pendientes/no requeridas siguen en pantalla e informe.

## Declaración y guardado

La consulta previa no reutiliza firmas anteriores: muestra candidatos, recuentos parciales y bloqueos, sin porcentaje favorable automático. Las casillas de maestro/casos nacen sin marcar y la cobertura real «sin valorar».

Para conservar, identificar maestro/fuentes/alcance/corte/límites, omisiones/cambios/retiradas/acciones y valorar **todas** las actividades conocidas. Declarar pertenencia, contraste individual y cobertura real requerida como cubierta/no cubierta/sin valorar; registrar motivo y acciones. No marcar comprobaciones no realizadas.

Se puede conservar una captura bloqueada para seguimiento. Sin maestro/todos los casos contrastados, pertenencia resuelta, requisito vigente y cobertura real valorada de las requeridas se bloquea el porcentaje. Una carencia nominal conocida o cobertura real declarada NO cubierta mantiene la actividad en D y no contribuye a N: no la excluye ni autoriza la tarea.

Las evidencias de requisitos computables y la de la declaración se verifican al guardar. La consulta nominal no valida automáticamente toda la evidencia primaria externa de Personal ni el maestro completo; eso corresponde al laboratorio.

## Historial y PDF

Cada captura conserva instante, versión/texto de reglas, entradas seguras y huella de fuente, declaración, resultado, evidencia, autor/firma real y motivo. No editar/borrar: corregir mediante otra captura, sin reescribir la anterior. «Fuente coincide» significa coincidencia técnica de datos/controles al consultar, no recertificación de disponibilidad o evidencias; cambios o caducidad señalan desactualización.

PDF previo e histórico: centro, emisión/corte, autor, reglas, N/D/nominal/bloqueos, declaración/evidencia fijadas si existe, pertenencia y resultado por actividad, titular/suplencia y detalle nominal profesional. Se auditan bytes exactos y el contenido guardado con HMAC. Cambios/caducidad o permisos revocados durante render impiden entregar una copia obsoleta. No es firma digital incrustada, cifrado del PDF ni custodia institucional definitiva.

## Pendiente del laboratorio

Validar maestro/actividades/alcances, dotación/suplencia, criterios y evidencia nominal primaria, identidades históricas y disponibilidad real al corte. Aceptar/versionar reglas de pertenencia/inclusión, frecuencia/corte, responsables, metas, procedimientos/independencia, aprobación/entrada en vigor y custodia. La programación y las pruebas técnicas no dan esas comprobaciones por realizadas, no crean autorizaciones ni liberan tareas.
