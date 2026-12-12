using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using QMSFlowDoc.Domain.Identity;
using QMSFlowDoc.Infrastructure.Persistence;
using QMSFlowDoc.Infrastructure.Services.Documents;

namespace QMSFlowDoc.Web.Services;

public sealed record IndicatorConcordanceItem(string Code, string Name, string AvailableEvidence, string MissingData, string NextStep);
public sealed record IndicatorConcordanceSource(string Code, string Edition, string FileName, string Sha256, string State);
public sealed record IndicatorConcordanceView(string Version, DateOnly ReviewedOn, IReadOnlyList<IndicatorConcordanceItem> Items, IReadOnlyList<IndicatorConcordanceSource> Sources, bool CanPrint);
public sealed record IndicatorConcordancePdf(byte[] Bytes, string FileName, ControlledRecordReport Report, string SnapshotHash);
public interface IIndicatorConcordanceRenderer { byte[] Render(ControlledRecordReport report); }
public sealed class IndicatorConcordanceRenderer : IIndicatorConcordanceRenderer
{
    public byte[] Render(ControlledRecordReport report) => new ControlledRecordPdfService().Create(report);
}

/// <summary>Technical gap assessment against supplied working documents, not a second normative catalogue.</summary>
public static class IndicatorConcordanceCatalog
{
    public const string Version = "1.29";
    private const string ExternalSourceSupport = "Existe contrato de fuente y registro manual de agregados con evidencia, firma real, revisiones HMAC/PDF y cálculo local provisional por componentes; pendiente, sin población e I-12 sin tasa se distinguen. MiniLIS aporta recibo técnico/revisión de brechas, no custodia bruta ni equivalencia semántica o población validada. Ningún circuito aprueba indicadores institucionales automáticamente. ";
    public static readonly DateOnly ReviewedOn = new(2026, 10, 29);
    public const string Scope = "Conciliación técnica de diseño con el cuadro aportado por el laboratorio. No es otro cuadro normativo, acta REG-CIT-EVAL-003-01, configuración aprobada ni evaluación de cumplimiento del laboratorio. Se conservan los doce códigos, sin copiar sus fórmulas/metas a un catálogo paralelo. Las definiciones completas permanecen en IND-CIT-EVAL-001. Las fuentes examinadas figuran como borradores; se aceptan como especificación de implantación, no como aprobación o entrada en vigor. Las brechas describen el modelo/circuitos revisados, no la existencia o calidad de registros reales. Solo se leen la cuenta/permisos del emisor y el nombre del centro. No se consultan datos clínicos ni registros de IQC, EQA, Personal u otros módulos ni el catálogo del Gestor Documental. Una evidencia parcial no permite declarar calculado el indicador. No se crean indicadores, metas, actas, acciones ni aprobaciones. Los metadatos y huellas identifican los archivos examinados el 29/10/2026; no se verifica ahora su ubicación, disponibilidad, firma o vigencia. Cambiar los PNT o el programa exige revisar esta conciliación. PDF de consulta sin firma digital, cifrado o custodia definitiva; no certifica conformidad ISO.";
    public const string OperationalWarning = "Concordancia con IND-CIT-EVAL-001 v2.1 (especificación pendiente de aprobación): IQC_REJECTED_SHARE cuenta filas REJECTED, no sesiones programadas con IQC conforme antes del uso asistencial; no es I-04 ni su complemento válido. EQA_UNSATISFACTORY_SHARE usa una cohorte por Year y evaluación computable, no demuestra el componente de rondas evaluables recibidas de I-05 ni su componente separado de cobertura de métodos. No obtener I-05 como 100 menos esa proporción. La clasificación de resultados y la población deben conciliarse con la configuración local; estos cálculos siguen siendo solo resúmenes operativos.";

    public static IReadOnlyList<IndicatorConcordanceSource> Sources { get; } = Array.AsReadOnly(new[]
    {
        new IndicatorConcordanceSource("IND-CIT-EVAL-001", "2.1 BORRADOR", "IND-CIT-EVAL-001_Cuadro_transversal_v2.1.docx", "23CF7A55632F76F8748BE41229D36AB933F5C96871D91BCCC7AFEB8D42201D9A", "Especificación aportada por el usuario; aprobación y efecto pendientes"),
        new IndicatorConcordanceSource("PNT-CIT-EVAL-003", "REV 2026-09-A", "PNT-CIT-EVAL-003_REV_2026-09-A.docx", "81D83768969F9D9B9204AC32E9240E206488AB7D509142767550A093116A2E83", "Borrador pendiente de aprobación según documento e índice consultados"),
        new IndicatorConcordanceSource("REG-CIT-EVAL-003-01", "1.1 BORRADOR", "REG-CIT-EVAL-003-01_Revision_indicadores_objetivos_v1.1.docx", "9321ED2C523B0398D6FE1FC2D68D5F916039B68DB0C5D143AF22D8D0FAE38D51", "Modelo de revisión pendiente de aprobación; no es un acta cumplimentada"),
        new IndicatorConcordanceSource("IND-CIT-001", "REV 2026-09-18 CORR 2026-10-18", "IND-CIT-001_REV_2026-09-18_CORR_2026-10-18.docx", "1586690112A4FF84CA2790972FA193FB93F870C3CEA926A618DB2880B995A83B", "Índice consultado: identifica los tres documentos anteriores como borradores; no acredita implantación")
    });
    public static IReadOnlyList<IndicatorConcordanceItem> Items { get; } = Array.AsReadOnly(new[]
    {
        new IndicatorConcordanceItem("I-01", "Calidad y adecuación preanalítica",
            ExternalSourceSupport + "QMS permite documentar NC y acciones sobre incidencias detectadas; no es el registro completo de recepción de muestras del SIL.",
            "Población completa de muestras recibidas, clave seudonimizada para deduplicar una muestra, incidencia preanalítica/causa/impacto y periodo. Contar NC no sustituye contar muestras.",
            "Conciliar una extracción PRE/SIL agregada y validada, sin copiar identificadores de paciente ni crear un registro paralelo de recepción."),
        new IndicatorConcordanceItem("I-02", "Cumplimiento de TAT",
            ExternalSourceSupport + "Métodos/Cartera conservan información y revisiones; las quejas o contingencias pueden documentar retrasos concretos, no todos los informes asistenciales.",
            "Reloj y objetivos de ANX-CIT-010, prestación/urgencia, informes elegibles emitidos, hitos temporales y pendientes vencidos al corte. No existe una cohorte completa SIL en este módulo.",
            "Definir la extracción SIL por prestación/urgencia y conservar aparte los pendientes; no usar fechas de alta de QMS o reclamaciones como TAT clínico."),
        new IndicatorConcordanceItem("I-03", "Repetición y no evaluabilidad analítica",
            ExternalSourceSupport + "Métodos, IQC y NC aportan evidencia técnica, pero sus filas no identifican todos los estudios asistenciales realizados o repetidos.",
            "Estudio único, repetición planificada/no planificada, causa analítica/preanalítica, no evaluabilidad y total de estudios del periodo, sin doble cómputo.",
            "Conciliar ANA/TEC/SIL como fuente primaria; no equiparar una fila IQC rechazada, una NC o un resultado EQA a un estudio repetido."),
        new IndicatorConcordanceItem("I-04", "Conformidad de IQC",
            "Registro local de jornadas programadas: una jornada por citómetro, unidad confirmada por el laboratorio. Conserva programa declarado de controles, intentos, intervalos de uso declarados, cancelación previa justificada, revisión autenticada y PDF de jornada/mes. El cálculo local mantiene faltantes en el denominador y conserva los fallos y recuperaciones; no habilita equipos ni liberación clínica.",
            "Sesiones programadas completas del laboratorio: validar cobertura de calendario, programa/criterios/validez de QC por citómetro, evidencia primaria de todos los intervalos asistenciales, recuperación e impacto y exclusiones. Hay enmiendas versionadas con originales y revisiones previas conservados, antes/después y verificación contra auditoría HMAC; requieren nueva revisión. Referencias/intervalos siguen declarados: faltan validación/configuración institucional y custodia definitiva. El registro local no acredita por sí solo I-04 global.",
            "Validar la fuente CAL/EQ completa y sus controles/intervalos para cada jornada por citómetro, conservando fallo, recuperación y gestión. Validar también el circuito de enmiendas con operadores; retiradas lógicas solo por administrador y error factual acreditado, nunca para borrar un fallo real. No etiquetar IQC_REJECTED_SHARE ni 100 menos ese valor como I-04."),
        new IndicatorConcordanceItem("I-05", "EQA/PEEC y cobertura externa",
            "A: fuentes por recepción real y registro independiente de participación/evaluabilidad, causas separadas, evidencia documental y revisión autenticada sin modificar resultados. Tres categorías satisfactorias confirmadas. Pendientes, fechas ausentes, papelera y decisiones no vigentes bloquean proporción local. B: expediente de cobertura por método, EQA/alternativa/brecha, evidencia, revisión y vigencia. Ambos conservan historia inmutable vinculada a auditoría HMAC y PDF por expediente. No generan metas, aprobación institucional ni liberación clínica.",
            "Dos componentes distintos: deben cumplimentarse y validarse las revisiones reales de todas las recibidas, no recepción, participación, causas/exclusiones y fuente completa; además aprobar configuración local. Para cobertura de métodos deben validarse cartera, alcances, frecuencia y suficiencia de alternativas. Las proporciones locales condicionadas no prueban completitud ni reconstruyen un cierre histórico. La existencia de pantallas no acredita implantación o conformidad.",
            "Validar participación/evaluabilidad y evidencias de A con el laboratorio, sin excluir resultados desfavorables ni imputar fechas desde Year. Completar y revisar la cobertura de métodos (B), permisos, configuración y custodia. No convertir EQA_UNSATISFACTORY_SHARE ni su complemento en I-05 institucional."),
        new IndicatorConcordanceItem("I-06", "Integridad de datos y trazabilidad",
            ExternalSourceSupport + "La auditoría HMAC, controles documentales y evidencias de sistemas apoyan la investigación técnica; no constituyen por sí mismos trazadores asistenciales completos.",
            "Selección de trazadores justificada por riesgo, cadena muestra-FCS-análisis-informe, lotes/versiones/recuperación aplicables y evaluación de cada trazador una sola vez.",
            "Referenciar la auditoría/trazadores institucionales y su evidencia seudonimizada. No usar número de eventos de auditoría o integridad criptográfica como porcentaje de trazabilidad clínica."),
        new IndicatorConcordanceItem("I-07", "Seguridad de informe y comunicación",
            ExternalSourceSupport + "NC y reclamaciones pueden recoger incidentes de comunicación/informe. No contienen el universo de comunicaciones clínicas requeridas y rectificaciones del SIL/HCE.",
            "Comunicaciones requeridas con trazabilidad/tiempos y rectificaciones prevenibles con impacto, conservadas como componentes separados, con causas y población completa.",
            "Conciliar POST/RIES/SIL. No usar mensajes de correo/Telegram de la centralita ambiental como comunicaciones clínicas ni sumar ambos componentes en una tasa."),
        new IndicatorConcordanceItem("I-08", "NC/CAPA en plazo y eficaz",
            "Control CAPA conserva originales, implantación/verificación independiente, conciliación, recurrencias e inventario con evidencia/historia HMAC/PDF. Añade I-08 técnico PROVISIONAL por original: definición confirmada por el usuario, verificación favorable Y conciliación de ficha; cierre en el hito más tardío, sin otra fecha manual ni contrastes premarcados. Nunca deduce cierre desde CompletedAt, VERIFIED o NC. Firmas reales tardías impiden éxito en plazo aunque las fechas declaradas sean antiguas; prórrogas no cambian D. Mantiene anteriores/sin original/archivadas/canceladas/recurrencias. Sin archivo autorizado (admin), inventario actual conciliado, originales/definición/contraste no muestra tasa. Capturas inmutables de reglas/entradas/definición/resultados y PDF sin copiar narrativas clínicas; no altera fuentes ni aprueba metas/indicador institucional.",
            "Validar procedencia/cobertura del objetivo original, fechas, criterios, vínculos y evidencia con el laboratorio. El seguimiento visible no acredita población completa ni búsqueda exhaustiva de recurrencias ni reconstrucción histórica. Faltan conciliación de casos heredados y validación institucional antes del cálculo. Los plazos/alertas heredados no se sincronizan. DueDate, CompletedAt, VERIFIED y texto solos no acreditan I-08.",
            "Cumplimentar revisión documental del inventario, validar fuentes/vínculos/pendientes anteriores y cobertura completa del laboratorio; resolver heredados sin original/control y validar regla de cierre, configuración y custodia. La declaración local no reemplaza esa validación. Solo después diseñar el cálculo institucional I-08, sin sustituir originales por prórrogas ni ocultar faltantes."),
        new IndicatorConcordanceItem("I-09", "Competencia y cobertura crítica",
            "Personal conserva competencias/autorizaciones e inventario de actividades críticas con requisito, dotación/titular/suplencia, fuente/evidencia e historia HMAC/PDF. Añade I-09 técnico PROVISIONAL: cada actividad una vez, N con requisito/autoridad/evaluación actuales y cobertura real DECLARADA frente a D requerido conocido. No cuenta perfiles como actividades ni compensa dotaciones entre ellas. Retiradas/futuras/pendientes requieren decisión explícita; activas no se excluyen para mejorar tasa. Sin maestro/casos contrastados, pertenencia/cobertura resueltas o D no muestra proporción. Capturas inmutables de reglas/entradas/contraste/resultado, firma y PDF; cambios/caducidad bloquean vistas obsoletas, no reescriben historia. No concede autoridad ni prueba disponibilidad real o población completa.",
            "Inventario maestro completo de actividades críticas requeridas y dotación/suplencia exigidas al corte, enlazado a autorización y evaluación vigentes por actividad. Un listado de personas o puestos no aporta ese denominador completo.",
            "Conciliar la matriz PER-001/REG-CIT-PER-001-09 y la cobertura por actividad, una vez cada actividad. No dividir personas autorizadas entre actividades ni inferir cobertura de funciones no inventariadas."),
        new IndicatorConcordanceItem("I-10", "Disponibilidad del servicio crítico",
            "Continuidad conserva calendarios e interrupciones/alternativas por prestación, fuentes fijadas e historia HMAC/PDF. Añade I-10 técnico PROVISIONAL: tasa de INDISPONIBILIDAD bruta/neta/no planificada sobre uniones UTC del horario transcurrido al corte, sin doble cómputo ni compensar otra causa simultánea; episodios iniciados, anteriores, clasificación pendiente y retirados separados. Sin D, fuente/clasificación/alternativas resueltas y contraste declarado de maestro/prestación no muestra tasas favorables. Capturas inmutables de reglas/entradas/contraste/resultado con evidencia, firma y PDF; cambios no reescriben anteriores. No agrega porcentajes de servicios ni acredita disponibilidad clínica, población completa, aprobación institucional o conformidad.",
            "Conciliar maestro/población completa de prestaciones, programación y episodios reales del periodo; contrastar causalidad, clasificación, solapamientos, autorización/eficacia de alternativas y fuentes históricas. Los registros locales actuales no validan completitud ni reconstruyen un cierre histórico. Quedan pendientes validación/configuración institucional y custodia antes de porcentaje y metas.",
            "Validar calendario e intervalos declarados con EQ/REA/INF, revisar alternativas y el circuito con operadores. No sumar días de avería, no descontar una alternativa de otra causa ni interpretar cero registros como disponibilidad completa. Después validar el cálculo institucional I-10."),
        new IndicatorConcordanceItem("I-11", "Continuidad y recuperación",
            "Continuidad conserva originales/correcciones, bases, ejecución/recuperación, fuentes fijadas, RTO/RPO y conciliación conjunta con contraste individual/maestro/omisiones/anteriores, evidencia e historia HMAC/PDF. Añade I-11 TÉCNICO PROVISIONAL: N documental en plazo y D por original conocido sin excluir cancelados/retirados/no ejecutados; muestra anteriores/futuros/sin original y desempeño separado. Firma real y fecha declarada deben estar en plazo. Porcentaje bloqueado si faltan originales, D o conciliación actual revisada/contrastada. Reglas versionadas, capturas inmutables de entradas/reglas/resultado, historia y PDF autenticados; cambios no reescriben anteriores. No acredita completitud, recuperación satisfactoria ni indicador institucional aprobado.",
            "Validar población/programación/originales completos, objetivos históricos, hitos y evidencia, medidas RTO/RPO, decisiones, comunicaciones y conciliación. El cálculo provisional no valida fuentes externas ni denominador completo. Aceptar/versionar interpretación institucional del cierre documental de no ejecutados/no recuperados, sin confundirlo con desempeño satisfactorio. Pendientes configuración/metas, responsables, custodia y aceptación real; no se activan aprobaciones. Cierre documental no equivale a recuperación satisfactoria.",
            "Cumplimentar y simular circuitos con operadores GEN-008; resolver heredados, fuentes/objetivos y pendientes, conservar no recuperación y resultados desfavorables, firmas reales y fechas declaradas separadas. Validar seguimiento conjunto y su población antes de I-11 institucional; no usar solo cerrados ni desplazar cohorte/excluir casos para mejorar resultados."),
        new IndicatorConcordanceItem("I-12", "Usuarios y reclamaciones",
            ExternalSourceSupport + "Quejas/Reclamaciones guarda recepción/canal, categoría, estado, acciones y cierre. Revisiones y Cartera pueden referenciar consultas/feedback, no necesariamente todo el universo de canales institucionales.",
            "Cobertura de consultas/feedback/reclamaciones por canal/tipo, plazos institucionales de respuesta/cierre, abiertos/vencidos previos, temas, mejoras y efecto. Un plazo de acción no equivale siempre al de respuesta de la queja.",
            "Referenciar GEN-004/EVAL/RIES y fuentes externas para una síntesis por componentes; no convertir un conteo de quejas o una tasa única en satisfacción de usuarios.")
    });
}

public sealed class IndicatorConcordanceService(IDbContextFactory<QmsDbContext> contexts, ControlledRecordAccessService access, IIndicatorConcordanceRenderer renderer)
{
    public async Task<IndicatorConcordanceView> ReadAsync(ClaimsPrincipal principal)
    {
        var actor = await access.RequireAsync(principal, "Quality", p => p.CanRead);
        await using var db = await contexts.CreateDbContextAsync(); await Require(db, actor.UserId, false);
        return new(IndicatorConcordanceCatalog.Version, IndicatorConcordanceCatalog.ReviewedOn, IndicatorConcordanceCatalog.Items, IndicatorConcordanceCatalog.Sources, actor.Permissions.CanPrint);
    }
    public async Task<IndicatorConcordancePdf> ExportAsync(ClaimsPrincipal principal)
    {
        var actor = await access.RequireAsync(principal, "Quality", p => p.CanPrint);
        string laboratory;
        await using (var db = await contexts.CreateDbContextAsync())
        {
            await Require(db, actor.UserId, true);
            laboratory = await db.SystemSettings.AsNoTracking().Where(s => s.Key == "Laboratory.OrganizationName").Select(s => s.Value).FirstOrDefaultAsync() ?? "QMSFlowDoc";
        }
        var capture = DateTime.UtcNow; var emission = Guid.NewGuid();
        var hash = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { IndicatorConcordanceCatalog.Version, IndicatorConcordanceCatalog.ReviewedOn, IndicatorConcordanceCatalog.Scope, IndicatorConcordanceCatalog.OperationalWarning, IndicatorConcordanceCatalog.Items, IndicatorConcordanceCatalog.Sources, laboratory, capture, emission })));
        var report = new ControlledRecordReport("QMSFlowDoc", "QMS-CONC / " + emission.ToString("N")[..12], "Concordancia técnica de indicadores", "Pendiente de validación", IndicatorConcordanceCatalog.Version, emission.ToString("N"), new[]
        {
            new ControlledRecordSection("ALCANCE", "Identificación y límites del análisis", new ControlledRecordField[] {
                new("Emisión", $"Centro: {laboratory}\nEmisor: {actor.Name}; cuenta: {actor.UserId}\nEmisión: {emission}; captura: {capture:dd/MM/yyyy HH:mm:ss} UTC\nAnálisis de fuentes/modelo: {IndicatorConcordanceCatalog.ReviewedOn:dd/MM/yyyy}; versión técnica: {IndicatorConcordanceCatalog.Version}\nHuella de instantánea SHA-256: {hash}"),
                new("Alcance", IndicatorConcordanceCatalog.Scope), new("Aviso sobre el resumen operativo", IndicatorConcordanceCatalog.OperationalWarning) }),
            new ControlledRecordSection("FUENTES", "Archivos examinados y procedencia", IndicatorConcordanceCatalog.Sources.Select(s => new ControlledRecordField(s.Code, $"Edición examinada: {s.Edition}\nArchivo: {s.FileName}\nEstado observado: {s.State}\nSHA-256 del archivo examinado: {s.Sha256}\nReferencia histórica del análisis, no verificación actual ni enlace a una versión aprobada del Gestor Documental.", true)).ToList()),
            new ControlledRecordSection("BRECHAS", "Evidencia parcial y requisitos pendientes I-01 a I-12", IndicatorConcordanceCatalog.Items.Select(i => new ControlledRecordField(i.Code + " · " + i.Name, $"Estado: no calculado como indicador formal en esta entrega.\nEvidencia parcial disponible en el modelo/circuitos QMS: {i.AvailableEvidence}\nDatos o reglas pendientes: {i.MissingData}\nSiguiente paso de implantación: {i.NextStep}", true)).ToList())
        });
        var bytes = renderer.Render(report);
        await using (var db = await contexts.CreateDbContextAsync())
        {
            await using var tx = await db.Database.BeginTransactionAsync(); var user = await Require(db, actor.UserId, true);
            DocumentControlSupport.Audit(db, actor.UserId, DocumentControlSupport.Name(user), "EXPORT_INDICATOR_CONCORDANCE_PDF", "IndicatorConcordance", emission, $"Versión técnica {IndicatorConcordanceCatalog.Version}; análisis {IndicatorConcordanceCatalog.ReviewedOn:yyyy-MM-dd}; captura {capture:O}; instantánea SHA-256 {hash}; PDF SHA-256 {Convert.ToHexString(SHA256.HashData(bytes))}");
            await db.SaveChangesAsync(); await tx.CommitAsync();
        }
        return new(bytes, $"Concordancia_indicadores_{emission:N}.pdf", report, hash);
    }
    private static async Task<ApplicationUser> Require(QmsDbContext db, Guid id, bool print)
    {
        var user = await DocumentControlSupport.PermissionAsync(db, id, "Quality", p => print ? p.CanPrint : p.CanRead);
        if (user.LockoutEnabled && user.LockoutEnd > DateTimeOffset.UtcNow) throw new UnauthorizedAccessException("Cuenta bloqueada.");
        return user;
    }
}
