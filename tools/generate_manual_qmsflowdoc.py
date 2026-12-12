from pathlib import Path
from datetime import date

from docx import Document
from docx.enum.section import WD_SECTION
from docx.enum.style import WD_STYLE_TYPE
from docx.enum.text import WD_ALIGN_PARAGRAPH, WD_BREAK
from docx.enum.table import WD_TABLE_ALIGNMENT, WD_CELL_VERTICAL_ALIGNMENT
from docx.oxml import OxmlElement
from docx.oxml.ns import qn
from docx.shared import Inches, Pt, RGBColor


ROOT = Path(__file__).resolve().parents[1]
OUT_DIR = ROOT / "output" / "manual"
OUT = OUT_DIR / "Manual_usuario_QMSFlowDoc.docx"

BLUE = "2E74B5"
DARK_BLUE = "1F4D78"
INK = "0B2545"
LIGHT_BLUE = "E8EEF5"
LIGHT_GRAY = "F2F4F7"
MUTED = "5B6573"
RISK = "9B1C1C"


def set_cell_shading(cell, fill):
    tc_pr = cell._tc.get_or_add_tcPr()
    shd = OxmlElement("w:shd")
    shd.set(qn("w:fill"), fill)
    tc_pr.append(shd)


def set_paragraph_note_style(paragraph, fill, border_color):
    p_pr = paragraph._p.get_or_add_pPr()
    shd = OxmlElement("w:shd")
    shd.set(qn("w:fill"), fill)
    p_pr.append(shd)
    borders = OxmlElement("w:pBdr")
    left = OxmlElement("w:left")
    left.set(qn("w:val"), "single")
    left.set(qn("w:sz"), "18")
    left.set(qn("w:space"), "8")
    left.set(qn("w:color"), border_color)
    borders.append(left)
    p_pr.append(borders)


def set_cell_margins(cell, top=80, start=120, bottom=80, end=120):
    tc = cell._tc
    tc_pr = tc.get_or_add_tcPr()
    tc_mar = tc_pr.first_child_found_in("w:tcMar")
    if tc_mar is None:
        tc_mar = OxmlElement("w:tcMar")
        tc_pr.append(tc_mar)
    for side, value in (("top", top), ("start", start), ("bottom", bottom), ("end", end)):
        node = tc_mar.find(qn(f"w:{side}"))
        if node is None:
            node = OxmlElement(f"w:{side}")
            tc_mar.append(node)
        node.set(qn("w:w"), str(value))
        node.set(qn("w:type"), "dxa")


def set_repeat_table_header(row):
    tr_pr = row._tr.get_or_add_trPr()
    tbl_header = OxmlElement("w:tblHeader")
    tbl_header.set(qn("w:val"), "true")
    tr_pr.append(tbl_header)


def set_table_widths(table, widths):
    table.autofit = False
    tbl_pr = table._tbl.tblPr
    tbl_w = tbl_pr.first_child_found_in("w:tblW")
    if tbl_w is None:
        tbl_w = OxmlElement("w:tblW")
        tbl_pr.append(tbl_w)
    tbl_w.set(qn("w:w"), "9360")
    tbl_w.set(qn("w:type"), "dxa")
    tbl_ind = tbl_pr.first_child_found_in("w:tblInd")
    if tbl_ind is None:
        tbl_ind = OxmlElement("w:tblInd")
        tbl_pr.append(tbl_ind)
    tbl_ind.set(qn("w:w"), "120")
    tbl_ind.set(qn("w:type"), "dxa")
    for row in table.rows:
        for idx, cell in enumerate(row.cells):
            cell.width = Inches(widths[idx])
            tc_pr = cell._tc.get_or_add_tcPr()
            tc_w = tc_pr.first_child_found_in("w:tcW")
            if tc_w is None:
                tc_w = OxmlElement("w:tcW")
                tc_pr.append(tc_w)
            tc_w.set(qn("w:w"), str(round(widths[idx] * 1440)))
            tc_w.set(qn("w:type"), "dxa")
            set_cell_margins(cell)
            cell.vertical_alignment = WD_CELL_VERTICAL_ALIGNMENT.CENTER


def set_run(run, size=11, bold=False, color="000000", italic=False):
    run.font.name = "Calibri"
    run._element.rPr.rFonts.set(qn("w:ascii"), "Calibri")
    run._element.rPr.rFonts.set(qn("w:hAnsi"), "Calibri")
    run.font.size = Pt(size)
    run.font.bold = bold
    run.font.italic = italic
    run.font.color.rgb = RGBColor.from_string(color)


def page_field(paragraph):
    paragraph.add_run("Página ")
    field = OxmlElement("w:fldSimple")
    field.set(qn("w:instr"), "PAGE")
    paragraph._p.append(field)
    paragraph.add_run(" de ")
    pages = OxmlElement("w:fldSimple")
    pages.set(qn("w:instr"), "NUMPAGES")
    paragraph._p.append(pages)


def add_text(doc, text, bold_lead=None):
    p = doc.add_paragraph(style="Normal")
    if bold_lead and text.startswith(bold_lead):
        r = p.add_run(bold_lead)
        set_run(r, bold=True, color=INK)
        r = p.add_run(text[len(bold_lead):])
        set_run(r)
    else:
        r = p.add_run(text)
        set_run(r)
    return p


def add_bullets(doc, items):
    for item in items:
        p = doc.add_paragraph(style="List Bullet")
        p.paragraph_format.space_after = Pt(4)
        p.paragraph_format.line_spacing = 1.25
        r = p.add_run(item)
        set_run(r)


def add_steps(doc, items):
    for item in items:
        p = doc.add_paragraph(style="List Number")
        p.paragraph_format.space_after = Pt(4)
        p.paragraph_format.line_spacing = 1.25
        r = p.add_run(item)
        set_run(r)


def add_note(doc, title, text, risk=False):
    p = doc.add_paragraph(style="Normal")
    p.paragraph_format.space_before = Pt(5)
    p.paragraph_format.space_after = Pt(2)
    set_paragraph_note_style(p, "FCE8E6" if risk else "F4F6F9", RISK if risk else DARK_BLUE)
    r = p.add_run(title)
    set_run(r, bold=True, color=RISK if risk else DARK_BLUE)
    p = doc.add_paragraph(style="Normal")
    p.paragraph_format.space_before = Pt(0)
    p.paragraph_format.space_after = Pt(0)
    set_paragraph_note_style(p, "FCE8E6" if risk else "F4F6F9", RISK if risk else DARK_BLUE)
    r = p.add_run(text)
    set_run(r, size=10.5)
    spacer = doc.add_paragraph()
    spacer.paragraph_format.space_after = Pt(2)


def add_table(doc, headers, rows, widths):
    table = doc.add_table(rows=1, cols=len(headers))
    table.style = "Table Grid"
    table.alignment = WD_TABLE_ALIGNMENT.LEFT
    set_table_widths(table, widths)
    header = table.rows[0]
    set_repeat_table_header(header)
    for i, value in enumerate(headers):
        cell = header.cells[i]
        set_cell_shading(cell, LIGHT_BLUE)
        p = cell.paragraphs[0]
        p.alignment = WD_ALIGN_PARAGRAPH.LEFT
        r = p.add_run(value)
        set_run(r, size=10, bold=True, color=INK)
    for row in rows:
        cells = table.add_row().cells
        for i, value in enumerate(row):
            p = cells[i].paragraphs[0]
            r = p.add_run(str(value))
            set_run(r, size=9.5)
    doc.add_paragraph().paragraph_format.space_after = Pt(2)
    return table


def add_code(doc, code):
    p = doc.add_paragraph(style="Normal")
    p.paragraph_format.space_before = Pt(4)
    p.paragraph_format.space_after = Pt(4)
    p.paragraph_format.line_spacing = 1.0
    set_paragraph_note_style(p, "F2F4F7", "6B7280")
    r = p.add_run(code)
    r.font.name = "Consolas"
    r._element.rPr.rFonts.set(qn("w:ascii"), "Consolas")
    r._element.rPr.rFonts.set(qn("w:hAnsi"), "Consolas")
    r.font.size = Pt(8.5)
    doc.add_paragraph().paragraph_format.space_after = Pt(2)


def add_heading(doc, text, level=1):
    p = doc.add_heading(text, level=level)
    p.paragraph_format.keep_with_next = True
    return p


def setup_document():
    doc = Document()
    section = doc.sections[0]
    section.top_margin = Inches(1)
    section.bottom_margin = Inches(1)
    section.left_margin = Inches(1)
    section.right_margin = Inches(1)
    section.header_distance = Inches(0.492)
    section.footer_distance = Inches(0.492)

    styles = doc.styles
    normal = styles["Normal"]
    normal.font.name = "Calibri"
    normal._element.rPr.rFonts.set(qn("w:ascii"), "Calibri")
    normal._element.rPr.rFonts.set(qn("w:hAnsi"), "Calibri")
    normal.font.size = Pt(11)
    normal.paragraph_format.space_after = Pt(6)
    normal.paragraph_format.line_spacing = 1.25
    for name, size, color, before, after in [
        ("Heading 1", 16, BLUE, 18, 10),
        ("Heading 2", 13, BLUE, 14, 7),
        ("Heading 3", 12, DARK_BLUE, 10, 5),
    ]:
        style = styles[name]
        style.font.name = "Calibri"
        style._element.rPr.rFonts.set(qn("w:ascii"), "Calibri")
        style._element.rPr.rFonts.set(qn("w:hAnsi"), "Calibri")
        style.font.size = Pt(size)
        style.font.bold = True
        style.font.color.rgb = RGBColor.from_string(color)
        style.paragraph_format.space_before = Pt(before)
        style.paragraph_format.space_after = Pt(after)
        style.paragraph_format.keep_with_next = True

    header = section.header.paragraphs[0]
    header.alignment = WD_ALIGN_PARAGRAPH.RIGHT
    r = header.add_run("QMSFlowDoc  |  Manual de usuario y administración")
    set_run(r, size=8.5, color=MUTED)
    footer = section.footer.paragraphs[0]
    footer.alignment = WD_ALIGN_PARAGRAPH.RIGHT
    r = footer.add_run("Versión 1.0 · 25/07/2026 · ")
    set_run(r, size=8.5, color=MUTED)
    page_field(footer)
    return doc


def cover(doc):
    for _ in range(7):
        doc.add_paragraph()
    p = doc.add_paragraph()
    p.alignment = WD_ALIGN_PARAGRAPH.CENTER
    r = p.add_run("QMSFlowDoc")
    set_run(r, size=30, bold=True, color=INK)
    p.paragraph_format.space_after = Pt(8)
    p = doc.add_paragraph()
    p.alignment = WD_ALIGN_PARAGRAPH.CENTER
    r = p.add_run("Manual de usuario, administración e instalación")
    set_run(r, size=18, color=BLUE)
    p.paragraph_format.space_after = Pt(20)
    p = doc.add_paragraph()
    p.alignment = WD_ALIGN_PARAGRAPH.CENTER
    r = p.add_run("Sistema de gestión de la calidad para laboratorios clínicos · ISO 15189")
    set_run(r, size=12, color=MUTED)
    p.paragraph_format.space_after = Pt(80)
    add_table(doc, ["Documento", "Valor"], [
        ("Versión", "1.0"),
        ("Fecha", "25 de julio de 2026"),
        ("Ámbito", "Usuarios, responsables de calidad y administración del servidor"),
        ("Estado", "Manual operativo de la versión web actual"),
    ], [1.7, 4.8])
    add_note(doc, "Uso previsto", "Este manual explica el uso de QMSFlowDoc como apoyo al sistema de gestión de la calidad. Debe complementarse con los procedimientos aprobados del laboratorio y no sustituye el juicio profesional ni los requisitos legales aplicables.")
    doc.add_page_break()


def contents(doc):
    add_heading(doc, "Índice", 1)
    entries = [
        "1. Introducción y alcance",
        "2. Datos técnicos, arquitectura y seguridad",
        "3. Requisitos e instalación en el PC servidor",
        "4. Inicio de sesión y navegación común",
        "5. Panel de control (Dashboard)",
        "6. Gestor documental",
        "7. Inventario y reactivos",
        "8. Personal y formación",
        "9. No conformidades y calidad",
        "10. Equipamiento",
        "11. Monitorización ambiental",
        "12. Métodos, validación e incertidumbre",
        "13. Evaluación externa de la calidad (EQA)",
        "14. Control interno de la calidad (IQC)",
        "15. Auditoría",
        "16. Mejora continua ISO",
        "17. Calendario",
        "18. Configuración del sistema",
        "19. Copias de seguridad, restauración y continuidad",
        "20. Buenas prácticas, incidencias y glosario",
    ]
    for entry in entries:
        p = doc.add_paragraph(style="List Number")
        p.paragraph_format.space_after = Pt(3)
        r = p.add_run(entry)
        set_run(r, size=10.5)
    add_note(doc, "Nota sobre el índice", "El índice es intencionadamente estático para que pueda consultarse también en PDF. En Word puede actualizarse o sustituirse por una tabla de contenido automática usando las etiquetas de título del documento.")
    doc.add_page_break()


def chapter_intro(doc):
    add_heading(doc, "1. Introducción y alcance", 1)
    add_text(doc, "QMSFlowDoc es una aplicación web de gestión de calidad diseñada para centralizar registros, evidencias y seguimientos propios de un laboratorio clínico. Reúne en un único sistema el control documental, los reactivos, el personal, los equipos, la calidad analítica, las no conformidades, las auditorías y la mejora continua.")
    add_text(doc, "El sistema está concebido como apoyo al cumplimiento de ISO 15189:2022. Facilita que los registros estén localizables, que los cambios queden trazados y que los responsables dispongan de alertas, indicadores y evidencias para su revisión. La responsabilidad última de aprobar procedimientos, evaluar resultados y tomar decisiones clínicas sigue siendo del laboratorio.")
    add_heading(doc, "Qué permite hacer", 2)
    add_bullets(doc, [
        "Controlar documentos mediante carpetas, versiones, revisiones, aprobación y consulta de la versión vigente.",
        "Gestionar catálogo, lotes, proveedores, caducidades, existencias y liberación de reactivos.",
        "Mantener expedientes de personal, formación, competencias y autorizaciones.",
        "Registrar equipos, mantenimiento, calibración, controles funcionales, incidencias y evaluación de impacto.",
        "Gestionar no conformidades, quejas, acciones CAPA, auditorías internas, riesgos, indicadores y revisiones por dirección.",
        "Registrar IQC y EQA, y documentar el desempeño y las acciones derivadas.",
        "Importar datos ambientales horarios, revisar límites configurables y generar informes PDF/CSV.",
        "Conservar una auditoría verificable de las operaciones y copias de recuperación controladas.",
    ])
    add_heading(doc, "Usuarios previstos", 2)
    add_table(doc, ["Perfil", "Uso habitual"], [
        ("Administrador", "Configuración, cuentas, permisos, límites ambientales, copias y mantenimiento técnico."),
        ("Responsable de calidad", "Documentos, auditoría, CAPA, riesgos, indicadores, auditorías y revisión por dirección."),
        ("Responsable técnico", "Métodos, equipos, IQC/EQA, reactivos y evaluación de incidencias."),
        ("Usuario autorizado", "Consulta y registro de datos conforme a los permisos asignados."),
    ], [1.55, 4.95])
    add_note(doc, "Principio de uso", "Cada dato debe registrarse por una persona autorizada, en el momento apropiado y con información suficiente para que un tercero pueda comprender qué ocurrió. Evite usar campos libres para información sensible que no sea necesaria.")


def chapter_tech(doc):
    add_heading(doc, "2. Datos técnicos, arquitectura y seguridad", 1)
    add_heading(doc, "Tecnología de la aplicación", 2)
    add_table(doc, ["Componente", "Implementación actual"], [
        ("Interfaz web", "ASP.NET Core 9 / Blazor Server interactivo, C# y HTML/CSS con componentes Bootstrap."),
        ("Lógica y acceso a datos", "C#, Entity Framework Core 9 y arquitectura por capas (dominio, aplicación, infraestructura, almacenamiento documental y web)."),
        ("Base de datos", "SQLite local en el servidor; se configura en un volumen local, no en una ruta UNC o recurso compartido."),
        ("Repositorio documental", "Directorio DocumentStorage separado de la base de datos, con rutas controladas por la aplicación."),
        ("Informes", "Generación de informes PDF para registros ambientales y exportación CSV del lote ambiental seleccionado."),
        ("Navegador cliente", "Aplicación web: los usuarios acceden desde navegador; los datos permanecen en el servidor."),
    ], [1.55, 4.95])
    add_heading(doc, "Medidas de seguridad incorporadas", 2)
    add_bullets(doc, [
        "Autenticación mediante ASP.NET Identity. La contraseña exige al menos 8 caracteres, mayúscula, minúscula, número y carácter no alfanumérico; se bloquea la cuenta tras 5 intentos fallidos durante 15 minutos.",
        "Cookies de sesión con HttpOnly, Secure, SameSite=Strict y duración configurada de 8 horas con renovación durante la actividad.",
        "Política global de autorización: una ruta requiere inicio de sesión salvo que la aplicación la marque explícitamente como pública. La auditoría está protegida antes de cargar su página.",
        "Redirección HTTPS y HSTS fuera del entorno de desarrollo. En producción debe instalarse un certificado TLS válido y protegerse el acceso de red.",
        "Limitación de intentos sobre el inicio de sesión (10 solicitudes por minuto), además del bloqueo de cuenta.",
        "Auditoría encadenada y firmada con HMAC-SHA-256. La clave HMAC se conserva fuera de la base de datos y de las copias, por lo que una modificación directa del archivo de datos no puede ocultarse recalculando hashes sin la clave.",
        "Claves internas de ASP.NET persistidas fuera de los datos y protegidas mediante DPAPI de Windows para la cuenta que ejecuta el servicio.",
        "Copias de recuperación verificables; el diseño admite cifrado EFS de Windows y manifiestos autenticados. La recuperación requiere revisar y verificar el conjunto antes de restaurar.",
        "Mensajes de error genéricos al usuario para no exponer detalles técnicos; el análisis se realiza en los registros del servidor.",
    ])
    add_note(doc, "Límite de seguridad", "La protección criptográfica no sustituye al control de acceso al servidor. El laboratorio debe restringir con ACL el acceso a datos, secretos y copias; mantener Windows actualizado; usar una cuenta de servicio exclusiva; y controlar el acceso físico y de administración al PC servidor.", risk=True)
    add_heading(doc, "Responsabilidades operativas", 2)
    add_bullets(doc, [
        "No almacenar la clave HMAC, contraseñas, bases de datos ni copias en Git, correo no cifrado o unidades personales.",
        "No ejecutar la aplicación bajo cuentas diferentes sin planificar el acceso a DPAPI/EFS y verificar la restauración.",
        "Revisar periódicamente usuarios, roles, auditoría, copias y actualizaciones de Windows/.NET.",
        "Documentar los cambios de configuración conforme al procedimiento de gestión del cambio del laboratorio.",
    ])


def chapter_install(doc):
    add_heading(doc, "3. Requisitos e instalación en el PC servidor", 1)
    add_heading(doc, "Requisitos recomendados", 2)
    add_table(doc, ["Elemento", "Recomendación"], [
        ("Sistema operativo", "Windows 10/11 Professional o Windows Server mantenido y unido al entorno controlado del laboratorio."),
        ("Procesador y memoria", "4 núcleos y 8 GB de RAM como referencia para una instalación pequeña; dimensionar según número de usuarios y documentos."),
        ("Almacenamiento", "SSD local con al menos 10 GB libres iniciales más espacio suficiente para documentos, base de datos y copias."),
        ("Runtime", ".NET 9 ASP.NET Core Runtime para ejecutar una publicación; .NET 9 SDK solo si se compila desde código fuente."),
        ("Red", "IP fija o nombre DNS interno; acceso HTTPS desde navegadores autorizados. No exponga el servicio directamente a Internet."),
        ("Navegadores", "Microsoft Edge, Google Chrome o Firefox mantenidos y con JavaScript habilitado."),
        ("Cuenta de servicio", "Cuenta local o de dominio exclusiva, sin privilegios de administrador salvo necesidad documentada; tendrá permisos solo en los directorios asignados."),
    ], [1.55, 4.95])
    add_heading(doc, "Preparar directorios", 2)
    add_text(doc, "Antes de la primera ejecución cree tres ubicaciones separadas: datos, secretos y copias. El directorio de datos contiene la base SQLite y DocumentStorage; los secretos contienen la clave HMAC y las claves DPAPI; las copias se ubican en otra unidad o recurso protegido. No coloque las copias dentro de DocumentStorage.")
    add_code(doc, "New-Item -ItemType Directory -Force C:\\QMSFlowDoc\\Data\nNew-Item -ItemType Directory -Force C:\\ProgramData\\QMSFlowDoc\\Secrets\nNew-Item -ItemType Directory -Force D:\\QMSFlowDoc-Backups")
    add_text(doc, "Aplique ACL con el principio de mínimo privilegio. La cuenta de servicio necesita modificar datos, DocumentStorage y secretos; los administradores autorizados pueden conservar acceso de recuperación. Los usuarios web no deben tener acceso directo a estas carpetas.")
    add_heading(doc, "Crear la clave HMAC de auditoría", 2)
    add_steps(doc, [
        "Abra PowerShell como administrador en el PC servidor.",
        "Cree la carpeta de secretos si todavía no existe.",
        "Genere 32 bytes criptográficamente aleatorios, conviértalos a Base64 y guárdelos en una única línea del archivo audit-hmac.key.",
        "Aplique ACL al archivo: cuenta de servicio y administradores de recuperación autorizados. No sincronice este archivo con una copia ordinaria.",
        "Registre en el procedimiento interno quién custodia la clave y cómo se recuperará en una contingencia.",
    ])
    add_code(doc, "$secrets = 'C:\\ProgramData\\QMSFlowDoc\\Secrets'\nNew-Item -ItemType Directory -Force $secrets | Out-Null\n$bytes = [byte[]]::new(32)\n[Security.Cryptography.RandomNumberGenerator]::Fill($bytes)\n[Convert]::ToBase64String($bytes) | Set-Content (Join-Path $secrets 'audit-hmac.key') -NoNewline")
    add_note(doc, "Custodia de la clave", "La primera línea es la clave activa para nuevos registros. En una rotación, añada la nueva clave en la primera línea y conserve las anteriores en líneas posteriores mientras existan registros que dependan de ellas. Nunca sustituya ni borre una clave histórica sin verificar el alcance.", risk=True)
    add_heading(doc, "Configurar variables de entorno", 2)
    add_code(doc, "[Environment]::SetEnvironmentVariable('QMSFLOWDOC_DATA', 'C:\\QMSFlowDoc\\Data', 'Machine')\n[Environment]::SetEnvironmentVariable('QMSFLOWDOC_SECRETS', 'C:\\ProgramData\\QMSFlowDoc\\Secrets', 'Machine')\n[Environment]::SetEnvironmentVariable('AuditIntegrity__KeyPath', 'C:\\ProgramData\\QMSFlowDoc\\Secrets\\audit-hmac.key', 'Machine')")
    add_text(doc, "Cierre y abra de nuevo la consola o reinicie el servicio para que las variables se apliquen. La cuenta que ejecuta QMSFlowDoc debe ser la misma que posee los permisos sobre dichos directorios y las credenciales DPAPI/EFS necesarias.")
    add_heading(doc, "Publicación y primera puesta en marcha", 2)
    add_steps(doc, [
        "Publique la aplicación con .NET 9 o copie una publicación validada al directorio de la aplicación. Mantenga el código fuente y los datos en ubicaciones distintas.",
        "Configure el certificado HTTPS y el nombre DNS interno antes de dar acceso a usuarios. Verifique que la URL abre con HTTPS sin advertencias en los clientes.",
        "Inicie la aplicación con la cuenta de servicio. En el primer arranque se prepara la base de datos y se verifica la integridad de auditoría.",
        "Acceda a /setup solo si es una instalación inicial y cree la primera cuenta administradora siguiendo el procedimiento del laboratorio. No utilice credenciales genéricas o compartidas.",
        "Ejecute el checklist de aceptación: inicio de sesión, permisos, auditoría, documento de prueba, copia/restauración de prueba e importación ambiental de prueba.",
    ])
    add_note(doc, "Producción", "Para un servicio permanente se recomienda publicar la aplicación detrás de IIS o como servicio de Windows bajo la cuenta de servicio, con arranque controlado y registro de eventos. Documente el puerto, certificado, cuenta, versión instalada y resultado de la cualificación/aceptación.")


def chapter_common(doc):
    add_heading(doc, "4. Inicio de sesión y navegación común", 1)
    add_text(doc, "Abra la dirección HTTPS comunicada por el administrador del sistema. Introduzca su usuario y contraseña personales. El sistema muestra el menú lateral con los módulos a los que tenga acceso; si un módulo no aparece o muestra acceso denegado, solicite la revisión del permiso, no use la cuenta de otra persona.")
    add_heading(doc, "Secuencia habitual", 2)
    add_steps(doc, [
        "Inicie sesión con su cuenta individual.",
        "Seleccione el módulo en el menú lateral. Las pantallas utilizan tarjetas de resumen, filtros, pestañas y tablas.",
        "Use los botones Nuevo, Guardar, Editar, Ver detalle o Cambiar estado conforme al permiso asignado.",
        "Revise las confirmaciones y los avisos. Una acción relevante debe quedar identificable en Auditoría.",
        "Cierre la sesión al finalizar o cuando deje el puesto sin supervisión.",
    ])
    add_heading(doc, "Convenciones de las pantallas", 2)
    add_table(doc, ["Elemento", "Significado"], [
        ("Tarjetas superiores", "Resumen rápido: registros activos, avisos, pendientes o indicadores."),
        ("Pestañas", "Separan tareas del mismo módulo; cambie de pestaña antes de crear un registro para comprobar el contexto."),
        ("Filtros", "Reducen la tabla sin borrar datos. Revise los filtros activos si no encuentra un registro."),
        ("Estados", "Indican el punto del ciclo de vida: borrador, en revisión, activo, cerrado, retirado, etc."),
        ("Historial/auditoría", "Evidencia del cambio. Debe consultarse antes de corregir un registro o cerrar una incidencia."),
    ], [1.55, 4.95])
    add_note(doc, "Integridad de datos", "No comparta sesiones ni modifique la base de datos directamente. Si un registro contiene un error, utilice el flujo de edición, versión, corrección o no conformidad previsto por el módulo para conservar la trazabilidad.")


def module_chapter(doc, number, title, purpose, tabs, workflow, example, controls=None):
    add_heading(doc, f"{number}. {title}", 1)
    add_text(doc, purpose)
    if tabs:
        add_heading(doc, "Áreas principales", 2)
        add_table(doc, ["Área", "Uso"], tabs, [1.8, 4.7])
    add_heading(doc, "Cómo trabajar", 2)
    add_steps(doc, workflow)
    add_heading(doc, "Ejemplo", 2)
    add_note(doc, "Ejemplo práctico", example)
    if controls:
        add_heading(doc, "Comprobaciones recomendadas", 2)
        add_bullets(doc, controls)


def chapters_modules(doc):
    module_chapter(doc, 5, "Panel de control (Dashboard)",
        "El Panel de control es la pantalla inicial. Consolida indicadores de documentos, reactivos, lotes caducados, equipos fuera de servicio, no conformidades y revisiones vencidas para orientar la prioridad de trabajo.",
        [("Indicadores", "Tarjetas con totales y alertas que permiten identificar situaciones pendientes."), ("Avisos", "Listado de elementos que requieren revisión: por ejemplo, documentos vencidos o existencias comprometidas."), ("Accesos", "Enlaces hacia el módulo donde se resuelve cada aviso.")],
        ["Revise las tarjetas al comienzo de la jornada o de la reunión de calidad.", "Seleccione un aviso para abrir el registro de origen.", "Evalúe el caso según el procedimiento local: actualizar documento, liberar lote, registrar incidencia o abrir una no conformidad.", "Tras resolverlo, vuelva al panel para confirmar que el indicador se actualiza."],
        "Si el panel indica dos documentos con revisión vencida, abra Gestor documental, filtre por revisión, asigne la revisión al responsable y registre el nuevo estado. No marque una revisión como resuelta sin evidencia documental.")

    module_chapter(doc, 6, "Gestor documental",
        "Controla los documentos del sistema de calidad: procedimientos, instrucciones, formularios, informes y otros registros controlados. Gestiona carpetas, metadatos, versiones, revisión, aprobación y la consulta de la versión vigente.",
        [("Carpetas y listado", "Clasificación y búsqueda de documentos; permite filtrar y ordenar por estado, revisión y otros metadatos."), ("Detalle", "Información general, responsable, estado, intervalo de revisión y próxima fecha de revisión."), ("Historial de versiones", "Relación de versiones y su trazabilidad. Sirve para demostrar qué versión estuvo vigente."), ("Estados y aprobación", "Flujo de borrador, revisión, aprobación/publicación o retirada, conforme a permisos."), ("Visualización segura", "Consulta o descarga del documento desde el repositorio controlado.")],
        ["Seleccione o cree la carpeta adecuada antes de subir el documento.", "Pulse Subir nuevo documento, adjunte el archivo y complete título, código/tipo, responsable, fechas y revisión prevista.", "Guarde como borrador; revise que metadatos y archivo corresponden.", "Use Enviar a revisión cuando el contenido esté preparado. El revisor documenta la decisión y el aprobador formaliza la aprobación según el flujo local.", "Para cambiar contenido ya vigente, cree Nueva versión; no sustituya el archivo antiguo fuera del sistema.", "Compruebe el historial y la fecha de próxima revisión antes de archivar o retirar un documento."],
        "Para actualizar el PNT-ENV-01, abra su ficha y cree versión 2.0 con la descripción “actualiza límites y flujo de revisión”. Adjunte el archivo revisado, envíelo a revisión y apruébelo solo cuando se hayan completado las firmas/roles requeridos. La versión anterior queda en historial.",
        ["Mantenga el archivo fuente y el PDF controlado conforme al procedimiento interno.", "No use nombres ambiguos como “final_final”. La versión, el estado y la fecha deben estar en los campos del sistema.", "Compruebe que los permisos impiden editar o aprobar a quien no esté autorizado."])

    module_chapter(doc, 7, "Inventario y reactivos",
        "Permite controlar el catálogo de reactivos, proveedores, lotes, existencia, condiciones de almacenamiento, caducidad, trazabilidad, liberación y ajustes de inventario.",
        [("Catálogo", "Alta y mantenimiento del reactivo, presentación, condiciones y datos de control."), ("Reactivos activos", "Consulta operativa de los artículos/lotes que pueden utilizarse."), ("Proveedores", "Alta y evaluación básica de proveedores asociados."), ("Lotes", "Número de lote, caducidad, recepción, existencias y liberación."), ("Trazabilidad", "Movimientos, ajustes y acciones realizadas sobre el inventario.")],
        ["Cree o seleccione el reactivo en Catálogo e introduzca las condiciones y el proveedor.", "Registre cada lote recibido con fabricante, número de lote, fecha de recepción, caducidad y cantidad.", "Compruebe criterios de aceptación y libere el lote únicamente si procede.", "Registre consumos y ajustes utilizando el motivo real; consulte el historial antes de corregir un movimiento.", "Revise avisos de bajo stock y caducidad y planifique reposición o retirada."],
        "Se recibe un control comercial: se registra el proveedor, se crea el lote LC-2407, se indica caducidad 31/12/2026 y cantidad 10. Tras revisar integridad, temperatura y documentación, el responsable lo libera. Cada consumo posterior se refleja como movimiento trazable.",
        ["No use un lote antes de su liberación cuando el procedimiento lo exija.", "Registre incidencias de recepción o conservación si el producto pudo verse afectado."])

    module_chapter(doc, 8, "Personal y formación",
        "Mantiene la competencia del personal mediante expedientes, actividades formativas, catálogo de competencias, evaluaciones y autorizaciones para procesos o firmas.",
        [("Personal", "Ficha de empleado y consulta de su situación."), ("Formación", "Actividades formativas y participación/resultado."), ("Competencias", "Catálogo y evaluaciones por persona."), ("Autorizaciones", "Autorizaciones vigentes, fechas y revocación cuando corresponda."), ("Detalle del personal", "Historial de formación, competencias y autorizaciones del profesional seleccionado.")],
        ["Dé de alta al profesional con los datos establecidos por el laboratorio.", "Registre la actividad formativa y asigne/complete la participación del personal.", "Cree o seleccione la competencia aplicable y documente la evaluación, fecha, evaluador y evidencia.", "Emita una autorización solo cuando se cumplan los requisitos definidos; indique el alcance y vigencia.", "Revise periódicamente vencimientos, cambios de puesto y revocaciones."],
        "Tras formar a una técnica en el procedimiento de citometría, registre la actividad, documente la evaluación práctica con resultado satisfactorio y emita la autorización “Procesamiento de muestras FCS” con fecha de revisión. El detalle de la persona mostrará las tres evidencias.",
        ["No confunda formación asistida con competencia demostrada: la evaluación debe quedar registrada.", "Revocar una autorización es preferible a borrar el histórico cuando cambia la situación profesional."])

    module_chapter(doc, 9, "No conformidades y calidad",
        "Centraliza el tratamiento de no conformidades, quejas/reclamaciones y acciones correctivas/preventivas (CAPA). Ayuda a documentar la evaluación del impacto, causa raíz, acciones y eficacia.",
        [("No conformidades", "Registro, clasificación, investigación, impacto, estado y acciones CAPA."), ("Quejas/reclamaciones", "Registro de comunicación, investigación, respuesta y evidencia de resolución."), ("Detalle", "Descripción, análisis de causa, cambio de estado, acciones y trazabilidad."), ("Eficacia", "Revisión y, cuando procede, verificación independiente de la acción.")],
        ["Abra una nueva no conformidad o queja tan pronto se detecte la situación.", "Describa hechos, fecha, origen, impacto potencial y medidas inmediatas de contención.", "Asigne investigación y documente causa raíz con evidencia suficiente.", "Cree acciones CAPA con responsable, plazo y resultado esperado.", "Compruebe eficacia antes de cerrar; use verificación independiente si el procedimiento lo exige."],
        "Una nevera registra 9,4 °C durante una hora. Se abre una no conformidad, se inmovilizan los reactivos afectados mientras se evalúa el impacto, se documenta la causa (puerta mal cerrada), se instala una señalización y se verifica en las semanas posteriores que no se repite. Solo entonces se cierra con evidencia.",
        ["Una acción no se considera eficaz por el mero hecho de estar ejecutada.", "Si existe posible impacto en paciente, refleje la evaluación y siga el procedimiento específico del laboratorio."])

    module_chapter(doc, 10, "Equipamiento",
        "Registra y mantiene el ciclo de vida de los equipos: identificación, especificaciones, recepción, aceptación, mantenimiento, calibración/metrología, controles funcionales, incidencias, reparaciones, impacto y baja.",
        [("Inventario de equipos", "Listado y alertas del parque de equipamiento."), ("Identificación", "Código interno, fabricante, modelo, ubicación, estado y responsable."), ("Especificaciones", "Datos técnicos, incluidos campos específicos para citómetros, pipetas, frío o LIS/software."), ("Recepción", "Control físico/documental, instalación y decisión de aceptación."), ("Metrología", "Planes y registros de mantenimiento, calibración, certificados y controles QC."), ("Incidencias", "Averías, intervenciones, reparación, impacto y retirada de servicio."), ("Registro histórico", "Trazabilidad de cambios, estados y auditoría.")],
        ["Registre el equipo antes de ponerlo en servicio.", "Complete recepción, instalación y aceptación clínica/técnica conforme a la cualificación local.", "Defina el plan de mantenimiento preventivo y, cuando aplique, plan de calibración/verificación.", "Registre cada certificado, control funcional, incidencia o intervención de SAT.", "Ante una avería, cambie el estado operativo, evalúe el impacto retrospectivo y documente la decisión de retorno o retirada."],
        "Para una pipeta nueva, cree el registro, adjunte/registre certificado de calibración, compruebe recepción e instalación, programe calibración anual y acepte el equipo antes del primer uso. Si falla un control gravimétrico, póngala fuera de servicio, registre reparación y evalúe las determinaciones afectadas.",
        ["No borre una incidencia para ‘limpiar’ el historial; documente la resolución y el cambio de estado.", "Los equipos de frío deben coordinarse con los registros de monitorización ambiental."])

    # Environmental detailed custom chapter
    add_heading(doc, "11. Monitorización ambiental", 1)
    add_text(doc, "Esta pantalla importa el fichero horario mensual de la centralita, conserva las lecturas y eventos, aplica límites configurables y permite revisar una semana de datos horarios, consultar el lote completo y emitir informes. Apoya el control de las condiciones ambientales e instalaciones de ISO 15189 §6.3.")
    add_heading(doc, "Formato de importación", 2)
    add_code(doc, "12/07/2026;23:00;NEVERA;5,2;NC\n12/07/2026;23:00;HABITACION;18,5;56\n12/07/2026;23:00;CENTRAL;Alarma resuelta")
    add_bullets(doc, [
        "NEVERA crea dos series: NEVERA con la temperatura de frigorífico y FREEZER/CONGELADOR con la temperatura indicada en el quinto campo.",
        "NC en el dato del congelador significa ‘sonda no conectada’; no se clasifica como temperatura fuera de rango, pero sí se contabiliza como incidencia de sonda NC.",
        "HABITACION contiene temperatura y humedad. CENTRAL conserva eventos de centralita, alarmas o notificaciones; no se incorpora a estadísticas térmicas.",
        "El archivo puede contener el mes completo. Las líneas duplicadas por fecha/hora/origen se omiten para no duplicar el lote.",
    ])
    add_heading(doc, "Límites iniciales y configuración", 2)
    add_table(doc, ["Magnitud", "Límite inicial"], [("Nevera", "2–8 °C"), ("Congelador", "−25 a −15 °C"), ("Habitación", "18–25 °C"), ("Humedad", "40–60 %")], [2.0, 4.5])
    add_text(doc, "Estos límites se modifican en Configuración > Límites de monitorización ambiental y se aplican a importaciones posteriores. Antes de cambiarlos, documente la justificación y valore el efecto en los registros futuros.")
    add_heading(doc, "Flujo mensual", 2)
    add_steps(doc, [
        "Conserve el .txt original en la ubicación documental definida por el laboratorio.",
        "Pulse Seleccionar archivo y elija el fichero del mes. Importe el archivo y revise el resultado: periodo, lecturas, duplicados, eventos CENTRAL, fuera de rango y sondas NC.",
        "En Lote mensual seleccione el lote por su etiqueta de mes/año y periodo. La etiqueta identifica el rango de fechas y el número de lecturas, no solo un identificador técnico.",
        "Seleccione la fecha de inicio de la semana que quiere representar. Las gráficas muestran todas las lecturas horarias de esa semana, con días en el eje X; las temperaturas aparecen en °C y la humedad en %.",
        "Revise primero las gráficas y después la tabla desplazable del lote completo, que permite consultar todas las filas sin limitarse a una muestra.",
        "Use Descargar CSV mensual para obtener todas las lecturas del lote seleccionado. Use Generar informe PDF para el informe del periodo/lote seleccionado.",
        "Archive el informe PDF y abra una no conformidad/CAPA cuando una desviación lo requiera."],
    )
    add_heading(doc, "Qué contiene el informe PDF", 2)
    add_bullets(doc, [
        "Resumen por origen: número de lecturas y valores mínimo, máximo y medio.",
        "Gráfica de temperatura de la nevera.",
        "Gráfica de temperatura del congelador si existen datos numéricos (NC se informa como sonda desconectada).",
        "Gráfica combinada de temperatura y humedad ambiental con ejes y unidades identificados.",
        "Listado/resumen de incidencias y eventos CENTRAL relevantes."],
    )
    add_note(doc, "Ejemplo práctico", "El archivo de julio contiene los 31 días. Al seleccionar la semana que comienza el 06/07, las gráficas muestran las 168 horas de ese intervalo. Un valor NC del congelador obliga a comprobar la sonda y evaluar el periodo afectado, pero no se mezcla con los valores fuera de −25 a −15 °C.")
    add_note(doc, "Tratamiento de desviaciones", "Una lectura fuera de rango debe evaluarse por duración e impacto sobre muestras, reactivos y equipos. Una sonda NC requiere restaurar la conexión, contrastar el dato por método alternativo y documentar la evaluación. Los eventos CENTRAL son evidencia adicional, no sustituyen la lectura medida.", risk=True)

    module_chapter(doc, 12, "Métodos, validación e incertidumbre",
        "Documenta los métodos analíticos, sus versiones, incertidumbre de medida y estudios de verificación/validación. El módulo permite que una versión pase de pendiente a aprobada conservando la justificación del cambio.",
        [("Nuevo método", "Código, nombre y categoría del método."), ("Incertidumbre de medida", "Analito, valor y unidad asociados al método."), ("Nueva versión", "Versión y descripción del cambio."), ("Verificación/validación", "Parámetro evaluado, resultado/criterio y número de experimentos."), ("Versiones pendientes", "Relación de versiones que requieren decisión de aprobación.")],
        ["Cree el método con un código inequívoco y nombre descriptivo.", "Registre la incertidumbre con analito, valor, unidad y base documental conforme al procedimiento metrológico.", "Cuando cambie el método, cree una versión nueva e indique claramente qué ha cambiado.", "Seleccione la versión y registre cada parámetro de verificación/validación: precisión, sesgo, linealidad u otro que aplique.", "Revise evidencia y apruebe la versión pendiente solo por la persona/rol autorizado. Consulte después la auditoría."],
        "Para el método HEM-PLT, se registra la versión 3.0 con el cambio “actualización de rango de linealidad”. Se documentan precisión y linealidad con los experimentos realizados. El responsable revisa los criterios de aceptación y aprueba la versión. La 2.0 se mantiene como historial.",
        ["La aprobación no debe preceder a la evidencia de verificación/validación requerida.", "Evite sobrescribir la versión aprobada: use nueva versión para preservar la trazabilidad."])

    module_chapter(doc, 13, "Evaluación externa de la calidad (EQA)",
        "Gestiona programas externos de evaluación de calidad, inscripciones, rondas, muestras, informes, resultados, desviaciones y CAPA asociadas.",
        [("Dashboard", "Indicadores de inscripciones, resultados satisfactorios, acciones abiertas y plazos."), ("Programas", "Ficha del proveedor/programa y pruebas o métodos asignados."), ("Inscripciones", "Participación anual y vigencia."), ("Rondas", "Hitos, muestras, envío, informe/certificado y evaluación del desempeño."), ("Desviaciones", "Resultados no satisfactorios y acciones correctivas con seguimiento.")],
        ["Cree o actualice la ficha del programa y asigne las pruebas/métodos pertinentes.", "Registre la inscripción anual y sus fechas clave.", "Para cada ronda, anote recepción, procesamiento, envío, informe y evaluación.", "Adjunte o referencie el informe/certificado según el procedimiento documental.", "Abra una desviación y CAPA ante resultado no satisfactorio o incumplimiento relevante; verifique eficacia."],
        "En una ronda EQA de hematología se registra la fecha de recepción, el código interno de muestra y la fecha de envío. Al llegar el informe se consigna el resultado satisfactorio. Si fuese no satisfactorio, se abre desviación, se investiga causa y se vincula la acción correctiva.")

    module_chapter(doc, 14, "Control interno de la calidad (IQC)",
        "Permite registrar y revisar resultados de control interno por equipo, analito y nivel de control, con estadísticas del lote e interpretación de reglas de Westgard como apoyo a la monitorización del desempeño analítico.",
        [("Filtros", "Selección de equipo, analito y nivel de control."), ("Estadísticas", "Resumen del lote para interpretar tendencia y dispersión."), ("Reglas de Westgard", "Apoyo a la evaluación de alertas/reglas configuradas para el control."), ("Historial", "Resultados previos del control seleccionado."), ("Registro", "Alta de un nuevo resultado de control.")],
        ["Seleccione primero equipo, analito y nivel de control correctos.", "Revise la media, desviación y resultados anteriores antes de aceptar una corrida.", "Registre el resultado con fecha, lote de control y observaciones necesarias.", "Evalúe las reglas o alertas antes de liberar resultados analíticos cuando el procedimiento lo requiera.", "Documente la acción y la resolución de cualquier desviación observada."],
        "Antes de liberar una tanda de hemogramas, el técnico selecciona el analizador y nivel de control, registra el valor de plaquetas y revisa la gráfica/estadística. Si una regla indica desviación, se sigue el PNT de IQC y se documenta la investigación antes de informar pacientes.")

    module_chapter(doc, 15, "Auditoría",
        "La pantalla de Auditoría permite consultar los cambios relevantes registrados por el sistema y verificar la integridad de la cadena de auditoría. Está disponible únicamente para usuarios autorizados.",
        [("Verificación de integridad", "Indica si el encadenamiento de firmas de auditoría es válido."), ("Filtros y listado", "Consulta de operaciones por fecha, usuario, tipo de entidad o acción, según disponibilidad."), ("Detalle", "Datos de la operación registrada para apoyar investigación y revisión.")],
        ["Abra Auditoría con un usuario autorizado.", "Compruebe el aviso de integridad antes de una auditoría interna, restauración o investigación relevante.", "Filtre por usuario, fecha, registro o tipo de acción para localizar la evidencia.", "Contraste el hecho con la documentación o el registro operativo correspondiente.", "Si aparece alerta de integridad, detenga acciones sobre los datos, preserve evidencias y comuníquelo al administrador y responsable de calidad."],
        "Durante la revisión de una no conformidad se necesita saber quién cerró la acción. Se filtra por el registro/fecha, se identifica la transición de estado y se revisa la evidencia vinculada. Si la auditoría informa integridad no válida, se inicia el procedimiento de incidente y no se intenta reparar manualmente la base.",
        ["La auditoría sirve para trazabilidad; no sustituye a la revisión de la evidencia original.", "La clave HMAC debe permanecer fuera de base/copia; no intente ‘recalcular’ o modificar registros de auditoría."])

    module_chapter(doc, 16, "Mejora continua ISO",
        "Agrupa herramientas de gestión para riesgos, auditorías internas, revisión por dirección, indicadores, proveedores, control ISO e imparcialidad. Facilita preparar evidencias y planes de seguimiento.",
        [("Riesgos", "Identificación, evaluación, controles y revisión de eficacia."), ("Auditorías internas", "Planificación de auditorías y registro de hallazgos."), ("Revisión dirección", "Entradas, resultados, acciones y decisiones de la revisión."), ("Indicadores", "Registro y revisión de indicadores de calidad."), ("Proveedores", "Evaluación y seguimiento de proveedores."), ("Control ISO", "Matriz/configuración de seguimiento del sistema."), ("Imparcialidad", "Declaraciones, revisión y gestión de posibles conflictos.")],
        ["Registre el riesgo o hallazgo con contexto, evaluación y responsable.", "Defina acciones proporcionales, plazo e indicador/evidencia de eficacia.", "Planifique auditorías internas y documente los hallazgos y su cierre.", "Antes de la revisión por dirección, recopile indicadores, incidencias ambientales, no conformidades, EQA/IQC, proveedores, recursos y cambios.", "Registre decisiones, recursos asignados y acciones. Dé seguimiento en la siguiente revisión.", "Solicite y revise declaraciones de imparcialidad conforme al alcance definido."],
        "En la revisión por dirección se observa aumento de sondas NC. Se registra como entrada, se decide revisar el plan de mantenimiento de centralita, se asigna responsable y plazo y se define un indicador mensual. En la siguiente revisión se documenta si la medida fue eficaz.")

    module_chapter(doc, 17, "Calendario",
        "Muestra los eventos y plazos del sistema en una vista mensual y en un listado global ordenado. Es útil para coordinar revisiones, vencimientos, mantenimiento, formación o actividades planificadas.",
        [("Vista mensual", "Navegación por meses y selección de un día."), ("Eventos del día", "Detalle de los eventos asociados a la fecha seleccionada."), ("Listado global", "Relación cronológica para localizar próximos compromisos.")],
        ["Navegue al mes que desea revisar.", "Seleccione un día para ver eventos concretos.", "Use el listado global para priorizar actividades próximas.", "Abra el módulo de origen si el evento requiere acción o registro adicional.", "Tras ejecutar una actividad, actualice su registro en el módulo correspondiente; el calendario no sustituye la evidencia de ejecución."],
        "A comienzo de mes, el responsable revisa el calendario y detecta una calibración programada y una revisión documental. Abre Equipamiento y Gestor documental, confirma responsables y registra la ejecución al completarse.")

    module_chapter(doc, 18, "Configuración del sistema",
        "Concentra la administración general, usuarios, permisos, copias de seguridad, límites ambientales y tipos documentales. El acceso debe limitarse a administradores designados.",
        [("General", "Información de laboratorio y estado básico del sistema."), ("Usuarios", "Alta, edición, activación/desactivación y gestión de cuentas."), ("Permisos", "Matriz de acceso por rol/usuario según la configuración disponible."), ("Copias", "Parámetros, historial/manifiestos y conjuntos verificables de recuperación."), ("Límites ambientales", "Mínimos y máximos para nevera, congelador, habitación y humedad."), ("Tipos documentales", "Catálogo que clasifica los documentos controlados.")],
        ["Revise y actualice los datos generales del laboratorio cuando exista cambio aprobado.", "Cree cuentas individuales y asigne solo los permisos necesarios. Desactive cuentas al finalizar la relación profesional.", "Revise permisos tras cambios de puesto o responsabilidad.", "Defina y compruebe la estrategia de copias; consulte manifiestos y conjuntos verificables antes de restaurar.", "Cambie límites ambientales solo con justificación y tenga en cuenta que afectan a importaciones posteriores.", "Mantenga los tipos documentales controlados para evitar clasificaciones duplicadas o ambiguas."],
        "Al incorporarse una nueva responsable técnica, el administrador crea una cuenta individual, asigna los permisos de equipos, métodos e IQC necesarios y deja sin permisos de administración de copias si no forma parte de su función. La modificación queda auditable.",
        ["No habilite cuentas genéricas o compartidas.", "Cambiar límites o permisos exige evaluación y documentación conforme a gestión del cambio."])


def chapter_backups(doc):
    add_heading(doc, "19. Copias de seguridad, restauración y continuidad", 1)
    add_text(doc, "Las copias no son válidas por el simple hecho de haberse creado: deben estar protegidas, verificadas y ser restaurables. QMSFlowDoc conserva información de conjuntos y manifiestos de recuperación para apoyar esta comprobación.")
    add_heading(doc, "Política mínima recomendada", 2)
    add_bullets(doc, [
        "Realice copias programadas de la base de datos y del repositorio DocumentStorage con frecuencia acorde al volumen y criticidad.",
        "Mantenga la copia fuera del disco de datos principal y con acceso restringido. Aplique la regla de continuidad establecida por el laboratorio (por ejemplo, varias copias en medios distintos).",
        "Proteja las copias mediante EFS si está habilitado. Conserve el certificado EFS de la cuenta de servicio y documente agentes de recuperación autorizados.",
        "No incluya audit-hmac.key en las copias ordinarias. La custodia y recuperación de la clave se realiza por canal protegido y separado.",
        "Verifique periódicamente conjuntos de recuperación y ejecute restauraciones de prueba en entorno aislado. Documente fecha, operador, duración y resultado.",
    ])
    add_heading(doc, "Recuperación controlada", 2)
    add_steps(doc, [
        "Declare el incidente y preserve el estado del servidor; no sobrescriba los datos afectados sin autorización.",
        "Identifique el último conjunto de recuperación verificado y compruebe su manifiesto/integridad mediante el procedimiento y herramienta de recuperación aprobados.",
        "Asegure que están disponibles la cuenta/credencial EFS correspondiente y las claves necesarias para verificar auditoría.",
        "Restaure primero en un entorno aislado cuando sea viable, arranque QMSFlowDoc y verifique acceso, documentos, auditoría HMAC y coherencia de datos.",
        "Autorice la puesta en producción, registre la intervención y evalúe el impacto y las acciones preventivas."],
    )
    add_note(doc, "Punto crítico", "Cambiar de cuenta de ejecución, de servidor o de perfil de Windows puede impedir acceder a claves DPAPI o archivos cifrados con EFS. Planifique la migración y realice una restauración de prueba antes de retirar el equipo o la cuenta original.", risk=True)


def chapter_good_practices(doc):
    add_heading(doc, "20. Buenas prácticas, incidencias y glosario", 1)
    add_heading(doc, "Buenas prácticas de uso", 2)
    add_bullets(doc, [
        "Registre los datos cerca del momento en que se generan y con lenguaje objetivo.",
        "Use códigos estables y títulos descriptivos para documentos, métodos, equipos y lotes.",
        "No borre evidencia para corregir un error: utilice la versión, ajuste, cambio de estado o no conformidad que corresponda.",
        "Revise los avisos del Dashboard y los vencimientos del Calendario de manera periódica.",
        "Archive informes externos y PDF ambientales como registros controlados cuando el procedimiento del laboratorio lo requiera.",
        "Informe inmediatamente cualquier aviso de integridad, error repetido, acceso inesperado o discrepancia entre aplicación y evidencia física.",
    ])
    add_heading(doc, "Resolución inicial de problemas", 2)
    add_table(doc, ["Situación", "Acción inicial segura"], [
        ("No puedo iniciar sesión", "Compruebe usuario/contraseña y espere el desbloqueo si hubo varios intentos. No pruebe cuentas ajenas; contacte con el administrador."),
        ("No veo un módulo", "Solicite revisión de su permiso. Los módulos dependen del rol asignado."),
        ("La página muestra un incidente", "Anote fecha/hora, pantalla y acción realizada. Reintente una vez si es seguro y comuníquelo; no modifique archivos ni base de datos."),
        ("No se genera PDF/CSV", "Compruebe que hay un lote seleccionado y que el navegador permite descargas. Registre el incidente si persiste."),
        ("Alerta de integridad de auditoría", "Detenga cambios no imprescindibles, preserve evidencias y active el procedimiento de incidente/recuperación."),
        ("Sonda ambiental NC", "Restablezca/confronte la medición, evalúe el periodo afectado y documente la actuación. NC no equivale a una temperatura fuera de rango."),
    ], [2.1, 4.4])
    add_heading(doc, "Glosario", 2)
    add_table(doc, ["Término", "Definición"], [
        ("CAPA", "Acción correctiva y preventiva orientada a eliminar causa y verificar eficacia."),
        ("EQA", "Evaluación externa de la calidad o comparación interlaboratorio."),
        ("IQC", "Control interno de la calidad para monitorizar el desempeño analítico."),
        ("HMAC", "Código de autenticación con clave. En QMSFlowDoc protege la integridad verificable de la auditoría."),
        ("DPAPI", "Mecanismo de Windows para proteger secretos vinculados a una cuenta/equipo."),
        ("EFS", "Cifrado de archivos de Windows usado para proteger copias cuando está habilitado."),
        ("NC", "Sonda no conectada en el fichero ambiental del congelador; es una incidencia técnica, no una temperatura."),
        ("Lote ambiental", "Conjunto de lecturas importadas desde un archivo mensual, identificable por periodo y número de lecturas."),
    ], [1.4, 5.1])
    add_note(doc, "Cierre", "Mantenga este manual bajo control documental. Revíselo tras cambios relevantes de versión, arquitectura, seguridad, flujos de aprobación o requisitos del laboratorio.")


def main():
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    doc = setup_document()
    cover(doc)
    contents(doc)
    chapter_intro(doc)
    chapter_tech(doc)
    chapter_install(doc)
    chapter_common(doc)
    chapters_modules(doc)
    chapter_backups(doc)
    chapter_good_practices(doc)
    doc.save(OUT)
    print(OUT)


if __name__ == "__main__":
    main()
