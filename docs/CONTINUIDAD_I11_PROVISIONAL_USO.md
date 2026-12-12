# I-11: cálculo técnico provisional

Implementación 30/10/2026. Regla técnica `I11-TEC-1.0`, basada en el cuadro 2.1 BORRADOR aportado como especificación, **no aprobado institucionalmente**. Esta pantalla no valida registros reales, publica indicadores oficiales, establece metas ni acredita cumplimiento ISO. Las comprobaciones/aceptación del laboratorio se dejan a sus responsables, según lo solicitado.

## Acceso

Continuidad → seguimiento conjunto → conciliación conjunta → **I-11 · cálculo técnico provisional** (`/continuity/i11`). No hay otra entrada duplicada en el menú lateral. Seleccionar desde/hasta y pulsar Consultar; máximo 366 días. Al cambiar las fechas se bloquean guardar/PDF hasta reconsultar. Consulta de fuentes actuales, no reconstrucción de un cierre pasado. No sumar periodos solapados.

Se exige autenticación y lectura vigente de Calidad y Documentos. Conservar un cálculo exige edición y aprobación de Calidad, lectura de Documentos, contraseña actual, motivo y una evidencia aprobada/actual/en vigor con bytes verificados. Tener permiso de aprobación NO significa aprobar institucionalmente el indicador. PDF exige lectura e impresión de ambos apartados y vuelve a comprobar permisos/fuente después de renderizarlo.

## Qué calcula

- D: activaciones reales y simulacros conocidos cuyo **original aplicable de revisión/cierre** cae en el periodo civil Madrid, ambos extremos incluidos. Reprogramar no cambia el original. Correcciones factuales admin conservan los primeros valores y exigen cotejo; no revalidan evaluaciones previas.
- N: casos de D con fuentes/bases/evidencia actuales, hechos, revisión DOCUMENTARY_CLOSED actual, decisión/comunicación y evaluación aplicable, originales fijados coincidentes. Firma REAL y fecha declarada han de ser no futuras y no posteriores al original. Una fecha declarada antigua no oculta una firma tardía.
- Proporción provisional: N/D ×100, dos decimales. Se bloquea si D=0, existe cualquier caso conocido sin original (no puede asignarse cohorte), o falta conciliación actual revisada con limitaciones y contraste declarado de maestro/todos los casos. Los recuentos conocidos siguen visibles como diagnóstico parcial; no prueban población completa.
- Mantiene cancelados, retirados, no ejecutados y no recuperados en D cuando les corresponde. No excluye estos casos para mejorar el resultado. Retirados, sin cierre actual o pendientes no contribuyen a N.
- Un periodo en curso/futuro se identifica. Su D incluye todos los vencimientos originales del periodo conocido; los aún no vencidos se separan y no se llaman incumplimientos vencidos. No es resultado final del periodo.
- Anteriores abiertos, anteriores revisados tarde, posteriores y casos sin original se muestran aparte; no se borran por no pertenecer a D.

## Documentación y desempeño NO son lo mismo

RTO y RPO se comparan por separado con el objetivo y aplicabilidad declarados en la fuente fijada; no se extraen de textos libres ni se infieren del cierre nativo. No aplicable exige la justificación del circuito de origen; no evaluado no se convierte en cero. Los tiempos y hechos se registran en ejecución/recuperación, no en esta calculadora.

Un fallo RTO/RPO medido puede tener documentación correctamente evaluada en plazo. **N no significa recuperación satisfactoria**. Siempre se muestra el desempeño: métricas dentro/fuera de objetivo, pendientes/no aplicables, no ejecutado o no recuperado.

Interpretación técnica provisional a aceptar/versionar institucionalmente: un no ejecutado/no recuperado puede tener documentación revisada en plazo si su resultado negativo, ausencia de medidas, decisiones, comunicación y aplicabilidad están expresamente evaluados en el circuito de origen y tiene cierre documental actual. No se fabrican hitos ni tiempos para permitirlo. Si el laboratorio adopta otro tratamiento del numerador, deberá cambiarse la versión; nunca reinterpretar silenciosamente capturas anteriores.

Ejemplo: tres casos con original en octubre, dos documentalmente revisados en plazo y uno pendiente: N=2, D=3, 66,67% **provisional**, únicamente si no hay bloqueos del conjunto. Si uno de esos dos incumple RPO, el desempeño lo indica: no se presenta como recuperación satisfactoria. Si aparece otra activación sin original, el porcentaje queda bloqueado y se conservan todos los casos/recuentos.

## Conservar y exportar

Firmar/guardar crea una captura nueva con reglas exactas, fuente técnica segura, IDs de conciliación/revisión y de hechos/base, entradas tipadas, fechas, resultado, evidencia, motivo y autor/firma real. Puede guardarse un resultado bloqueado para seguimiento. No modifica los expedientes ni crea una fila de indicador institucional. No se introducen pacientes ni se copian causas, estudios o procesamiento manual clínico.

No se permite editar/borrar la captura. Una corrección requiere otro cálculo; el anterior conserva su resultado y versión. El historial identifica coincidencia/desactualización de fuentes y reglas. Coincidir la fuente no recertifica un documento antiguo ni transforma la captura anterior en un cierre histórico.

El PDF de consulta identifica que no es un cálculo guardado; el PDF histórico reproduce el resultado/reglas guardados sin recalcularlos. Ambos incluyen periodo, captura, emisor, límites, N/D/bloqueos, desempeño separado y detalle por caso con originales/correcciones, firma real y revisión declarada. La historia/datos guardados y la huella de los bytes exportados se auditan con HMAC; eso no es una firma digital incrustada en el PDF ni sustituye custodia institucional. Cambios concurrentes, revocación de permisos o fallo de auditoría impiden entregar el PDF.

## Fuera de alcance

No se han dado por realizadas las comprobaciones de los operadores ni validado el maestro externo. No se inventan responsables institucionales, inclusiones/exclusiones aprobadas, metas, alertas, fechas de aprobación/efecto ni datos reales. La regla es técnica versionada en código y fijada en cada cálculo; no hay un editor de fórmulas institucionales en esta pantalla. Quedan otros desarrollos de indicadores separados de esta fase.
