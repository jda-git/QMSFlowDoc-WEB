# QA técnica: recepción EQA y conciliación de cobertura

Fecha: 29/10/2026. Consulta 1.0-recepcion-inventario; concordancia 1.3. No es validación asistencial, aprobación institucional ni cierre de I-05.

## Resultado de implantación

- Nueva consulta /eqa/indicators, accesible desde EQA, Indicadores y concordancia, sin duplicación lateral.
- A usa RealReceiptDate y corte actual, no Year ni fecha de informe; conserva Year para contraste. Tres categorías satisfactorias confirmadas por el laboratorio por mensaje, con desglose y sin modificar resultados.
- Denominador observado de evaluadas computables explícito; pendientes/incoherentes, no evaluables, canceladas y fechas ausentes/futuras visibles. No se equipara ausencia de envío a no participación ni texto libre a causa/exclusión verificada.
- B incluye todos los métodos ACTIVE actuales, vínculos e inscripciones del año actual, independiente de A. No calcula porcentaje de cobertura sin requisitos, alternativas aprobadas y vigencia. Completa declarado no es cobertura acreditada.
- Solo lectura de negocio. PDF hace nueva captura con filtros mostrados, incluye fuentes mínimas y reglas, audita huellas antes de entrega y revalida permisos tras render. No crea indicadores, metas, aprobaciones, CAPA ni decisiones clínicas.

## Verificación ejecutada

- Web/proyecto Compliance compilan correctamente. Persisten advertencias previas de DPAPI Windows, nulabilidad y SQL de tests antiguos; sin nuevas advertencias del componente.
- 30 casos EqaIndicatorTests correctos en la batería final: recepción frente a Year, tres categorías, fechas de evaluación/envío, cero denominador, pendientes, archivos/padres eliminados, catálogo activo con datos incompletos, mappings duplicados/sin método, confirmaciones fechadas/ausentes/futuras, privacidad, permisos actuales, usuario bloqueado/inactivo, fallo de auditoría, instantánea ante cambios y más de 500 filas sin truncar. Componentes HTML probados con lector y usuario con acceso a Métodos.
- Batería completa: **1.197 correctas, 0 fallos, 0 omitidas**, 3 min 30 s. Resultado en scratch/eqa-indicators-qa/all-regression.trx. Incluye caso de navegación que marca únicamente EQA.
- Simulacros SQLite en memoria, sin pacientes ni modificaciones de negocio en la base real. Prueba de 11 recepciones: tres satisfactorias, una no satisfactoria, cinco pendientes/incoherentes, una no evaluable y una cancelada; proporción observada 75 %, sin declararla institucional.
- PDF A: cuatro páginas; A+B: siete; matriz actualizada: cinco. Las 16 páginas finales renderizadas y revisadas visualmente. Textos extensos fluyen con cabeceras/pies e identificadores, sin recortes/solapamientos. No se cambió el motor común.
- Sin cambios de modelo pendientes, migración o esquema. Misma base de **112 tablas**, filas originales sin cambios y 124 eventos de auditoría conservados; quick_check correcto y claves externas sin cambios.
- Copia consistente de comparación: scratch/eqa-indicators-qa/before-eqa-indicators.db. SHA-256: 193116853b4f96f312bc1e8aea548a60556c023c49a71694e0ed9296cb685034. Material QA excluido de Git.
- Auditoría verificada: válida, 124 eventos y 35 históricos recuperados, mismo checkpoint 48b42eb0-77aa-4f5a-a407-ceb1ad61fbad. Clave y anclaje externos sin cambios.
- Web recompilada/reiniciada en HTTPS 7130; login 200, nueva ruta sin sesión 302 al login. Permanecen avisos conocidos de certificado de desarrollo no confiable y recuperación documentada. No se alteró la confianza del certificado.

## Pendiente

Registrar y revisar evaluabilidad, causas de no participación/no evaluable y exclusiones; evaluar cobertura requerida por método, alternativas aprobadas, alcance/frecuencia y vigencia/evidencia. Validar fuentes completas, criterios/configuración y custodia con el laboratorio. No se ha realizado aquí validación operativa con usuarios/instrumentos reales, ni instalación productiva/cliente de escritorio. No se presenta B como calculado ni A como todo I-05.
