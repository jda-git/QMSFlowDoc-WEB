# QA de interrupciones por prestación y alternativas

Fecha: 30/10/2026. Versión técnica 1.0. Concordancia de indicadores 1.14; no aprobación institucional de IND-CIT-EVAL-001 2.1 BORRADOR.

## Alcance implementado

- Ruta autenticada /continuity/service-disruptions, enlazada desde prestaciones/calendario en Continuidad; sin duplicar el menú lateral.
- Registro por prestación, referencia inmutable, revisiones firmadas y retirada/reactivación reservadas a administrador. No se sobrescriben originales ni se cambian contingencias/equipos/cartera/indicadores.
- Tiempos locales Madrid con UTC y desplazamiento fijados; rechazo de horas inexistentes y elección explícita de hora repetida. Fin abierto recortado al corte de consulta.
- Alternativas por episodio; autorización declarada previa y evidencia actual de autorización/eficacia, alcance completo. Propuesta/no eficaz no descuentan; incompletitud deja neto pendiente. No compensan otra causa simultánea.
- Calendario fijado por revisión en cada entrada; un cambio posterior exige cotejo explícito antes de recuperar netos relevantes. Unión de tramos, recorte por planificación transcurrida, desgloses sin sumarlos si se solapan. Sin porcentaje institucional.
- Auditoría HMAC de identidad, contenido, secuencia y cabecera; ORM bloquea edición/borrado; firma fallida revierte la transacción. PDF con fuentes fijadas e historia, corte explícito y auditoría de bytes exactos, revalidación tras render.

## Pruebas específicas

44 casos nuevos superados en la ejecución dirigida (24 s). Incluyen resolución DST invierno/verano y elección repetida, ventanas solapadas/adyacentes, recortes y abiertos, alternativa ligada a otra causa, unión de alternativas, ausencia de eficacia, valoración pendiente relevante/no relevante, clasificación desconocida, equivalencia de resta con conjuntos discretos en 100 casos aleatorios reproducibles, versiones, cierre de abierto, restricciones de firma/datos/evidencia, cambio de calendario, retirada/reactivación, manipulación SQL/ORM/cabecera, permisos revocados durante render, fallo de firma, cuenta inactiva/anonimato/contraseña incorrecta, revisión concurrente durante PDF y HTML/ruta protegida.

Los simulacros se ejecutan en SQLite en memoria y sus PDF bajo scratch/service-disruptions-qa, sin crear declaraciones en la base real. La primera batería completa dio 1659/1660: una aserción de concordancia detectó que faltaba la palabra/advertencia de «solapamientos» en los pendientes de I-10. Se repuso expresamente, manteniendo la aserción. Batería FINAL: 1660 superadas, 0 fallos, 0 omisiones (duración declarada por VSTest 47 min 14 s); resultado compliance-final.trx. Compilación correcta; permanecen advertencias heredadas de plataforma/async/nulabilidad y SQL de pruebas anteriores, sin advertencias nuevas propias de este módulo.

## Migración y conservación

Copia consistente previa before-disruptions.db, SHA-256 A8F443B5910F28D2806DDE06E14F8B1876E71FC3316D0B4C188D0F733F7DA11B, sin copiar claves. Migración 20261030175101_AddServiceDisruptions: solo crea ServiceDisruptionRecords/Entries con FK restrictivas e índices únicos, sin modificar tablas anteriores. Ensayo sobre clon y aplicación REAL correctos: 124 tablas previas conservadas (esquema y filas), 126 actuales, tablas nuevas vacías; quick_check=ok y foreign_key_check sin variación. Modelo EF sin cambios pendientes. Auditoría real válida antes y después: 127 eventos, 35 históricos recuperados, recuperación 48b42eb0-77aa-4f5a-a407-ceb1ad61fbad. Clave HMAC y ancla sin regenerar ni copiar; metadatos conservados. Lanzador web reiniciado en segundo plano: PID 17520.

## Revisión visual

Comprobación HTTPS local tras arranque: /login HTTP 200; /continuity/service-calendar y /continuity/service-disruptions HTTP 302 a login sin sesión. Conservación de tablas/filas repetida después del arranque, correcta. Sin errores de arranque; permanecen avisos heredados sobre filtros EF, punto de recuperación histórico y certificado HTTPS de desarrollo no confiable. No se modifica confianza de certificados en esta fase.

PDF de episodio con alternativa (3 páginas A4) y PDF tras retirada (4 páginas A4), con centro/emisor, corte/periodo, minutos/unidades y advertencias, historia, motivo, referencias/SHA-256 documentales y calendario fijado. Todas las páginas finales renderizadas revisadas, además de las 6 páginas de concordancia 1.14, sin recortes, textos solapados ni entregar los simulacros como registros institucionales. El formato común aclara que una copia no constituye firma digital ni certificado ISO.

## Pendiente

Validación con operadores y fuentes reales, maestro/población completa, causalidad/clasificación, autorización y eficacia histórica de alternativas, configuración/aprobación/custodia institucional antes de numerador/denominador y porcentaje I-10. La implantación técnica no acredita conformidad ISO ni disponibilidad clínica.
