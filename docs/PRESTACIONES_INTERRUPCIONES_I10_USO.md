# Interrupciones por prestación y alternativas: guía de uso

Versión técnica 1.0, 30/10/2026. Preparación local de I-10, no indicador institucional ni certificación ISO.

## Acceso y permisos

Continuidad y contingencias > Prestaciones críticas y calendario > Interrupciones por prestación y alternativas. Ruta /continuity/service-disruptions. Requiere sesión y lectura de Calidad y Documentos. Registrar/revisar exige edición y aprobación de Calidad, lectura documental y confirmar contraseña actual. Imprimir exige impresión de ambas secciones. Administrador puede retirar por error factual y reactivar mediante nueva declaración; nunca elimina el historial. No introducir datos de pacientes.

## Antes de registrar

Debe existir una prestación con calendario actual, evidencia aprobada/en vigor y revisión no vencida. Conciliarlo con el maestro institucional de Cartera/horario; no identificar automáticamente prestación con un equipo. La prestación puede continuar aunque un equipo esté averiado. El nuevo módulo no cambia equipos, Cartera, Métodos, contingencias ni indicadores.

Seleccione un periodo (1-366 días civiles) y pulse Consultar. Solo se calcula sobre la consulta mostrada. La planificación de un periodo futuro no se imputa como tiempo transcurrido. Una consulta sin episodios no demuestra disponibilidad completa.

## Registrar y revisar un episodio

1. Seleccione prestación y «Nuevo episodio». Dé una referencia única e inmutable por prestación, por ejemplo INT-CIT-2026-018.
2. Declare clasificación (no planificada, planificada o sin clasificar), causa, alcance e impacto sobre el servicio. No basta copiar una alarma.
3. Introduzca inicio observado y, si consta, fin confirmado. Deje vacío el fin mientras esté en curso. No se estiman hechos futuros ni recuperación a partir de cierre de contingencia.
4. Las horas son Madrid. En una hora repetida por cambio de otoño, elija UTC+02 (primera ocurrencia) o UTC+01 (segunda) según evidencia. Horas inexistentes en primavera se rechazan. Se conservan local, desplazamiento e instante UTC; las consultas no reinterpretan estos instantes.
5. Puede vincular una contingencia existente: solo se fija su referencia, sin alterar su expediente ni copiar estudios afectados.
6. Coteje expresamente la revisión del calendario. Si cambió tras una declaración previa, escriba cómo afecta al episodio. Hasta cotejarlo en una nueva revisión firmada, sus netos relevantes quedan pendientes; no se recalcula silenciosamente un pasado con otro horario.
7. Valore todas las alternativas o su ausencia durante el episodio, seleccione evidencia actual/aprobada, responsable/seguimiento, motivo y contraseña. Firmar crea una entrada nueva autenticada.

Para cerrar un episodio abierto o corregir fechas, selecciónelo, coteje los datos y firme una nueva revisión. No se modifica la anterior. La revisión es del episodio entero: revise también sus alternativas e intervalos. Para un error factual, el administrador puede retirar con evidencia y motivo; no debe retirar un fallo real para mejorar resultados. Una reactivación no revive automáticamente una versión antigua.

## Alternativas

Cada intervalo pertenece únicamente a su episodio. Pueden declararse varias alternativas y periodos; sus solapamientos se unen, no se suman dos veces. «Propuesta/no eficaz» y «autorizada/no eficaz» no reducen tiempo. «Sin valorar» relevante o ausencia de valoración global dejan el neto pendiente.

Para «autorizada y eficaz» deben constar referencia y fecha real declarada de autorización anterior o igual al inicio efectivo, documento de autorización, documento de eficacia y confirmación de alcance completo de la prestación y causa de ese episodio. La aprobación actual del informe usado como evidencia no acredita por sí sola autorización en el pasado: registre la referencia histórica y su fecha real, y compruébela. Una alternativa parcial no permite reducir como si restableciera todo el servicio.

Ejemplo: episodio A de 09:00 a 12:00, alternativa eficaz propia de A desde 10:00 a 12:00; episodio B independiente de 11:00 a 13:00 sin alternativa. La unión bruta es 240 min (09:00-13:00); la neta es 180 min (09:00-10:00 y 11:00-13:00), no 60 min. La alternativa de A no compensa B.

Los intervalos de alternativa deben comenzar dentro del episodio y no exceder un fin confirmado. Un fin abierto de alternativa se recorta al fin del episodio o al corte de observación: no significa que la alternativa cesara físicamente en ese momento. Al cerrar el episodio, corrija cualquier fin explícito de alternativa que quede después del nuevo fin.

## Consulta, minutos y PDF

Se muestran planificación transcurrida, unión bruta declarada y unión neta local tras alternativas; desgloses planificado/no planificado solo si clasificación y valoración permiten interpretarlos. Los desgloses pueden solaparse: no sumarlos; use la unión combinada. Se recorta por vigencia, periodo, excepciones y ventanas planificadas del calendario. Cambios DST no resueltos del calendario bloquean totales. Los cálculos usan intervalos semiabiertos [inicio,fin) y minutos UTC reales, no días de avería.

El recuento distingue declaraciones activas iniciadas en periodo de las previas que intersectan planificación. Es un recuento de registros locales, no episodios institucionales validados. Toda la historia, incluidas retiradas y datos fuera del periodo, queda consultable.

PDF de consulta completa o de una prestación: se descarga como archivo e incluye emisor, centro, versión técnica, periodo, corte UTC, reglas, componentes y pendientes, hechos actuales, historia, motivos y referencias/huellas documentales fijadas. La entrega revalida permisos y fuentes; un cambio durante la generación exige reconsultar. Se audita SHA-256 de los bytes exactos. Las referencias fijadas no recertifican vigencia/bytes actuales de un archivo histórico. La fuente se consulta en su versión actual: no es reconstrucción de cómo se veía el registro en una fecha pasada.

## Pendiente de validación institucional

Cumplimentar con fuentes reales y contrastar con el laboratorio el maestro completo de prestaciones y calendario, causalidad, clasificación, autorización/eficacia, custodia y reglas del indicador. No hay porcentajes, metas, disponibilidad 100% ni activación automática de I-10. El cuadro de indicadores aportado sigue siendo borrador sin aprobación institucional.
