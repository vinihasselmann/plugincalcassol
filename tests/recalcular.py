"""Recalcula planilhas .xlsx (gravadas pelo openpyxl, sem valores em cache) e salva cópias com os
valores calculados, para serem lidas com openpyxl(data_only=True).

Dois recalculadores (etapa T0):
- "excel": Microsoft Excel via COM (pywin32). PC de casa. É o mesmo programa que a engenharia usa.
- "libreoffice": `soffice --headless --convert-to xlsx`. PC da empresa.
- "auto": Excel se disponível, senão LibreOffice.

Uso como módulo:
    from recalcular import recalcular
    usado = recalcular(["a.xlsx", "b.xlsx"], "saida/", "auto")   # grava saida/a.xlsx, saida/b.xlsx
"""
import os
import shutil
import subprocess

RECALCULADORES = ("auto", "excel", "libreoffice")


def _excel_disponivel():
    try:
        import win32com.client  # noqa: F401
    except ImportError:
        return False
    try:
        import winreg
        winreg.CloseKey(winreg.OpenKey(winreg.HKEY_CLASSES_ROOT, "Excel.Application"))
        return True
    except OSError:
        return False


def _soffice():
    return shutil.which("soffice") or next(
        (p for p in (r"C:\Program Files\LibreOffice\program\soffice.exe",
                     r"C:\Program Files (x86)\LibreOffice\program\soffice.exe") if os.path.exists(p)), None)


def disponiveis():
    """Lista os recalculadores instalados nesta máquina."""
    r = []
    if _excel_disponivel():
        r.append("excel")
    if _soffice():
        r.append("libreoffice")
    return r


def escolher(preferido="auto"):
    if preferido not in RECALCULADORES:
        raise ValueError(f"recalculador inválido: {preferido!r} (use {', '.join(RECALCULADORES)})")
    disp = disponiveis()
    if preferido == "auto":
        if not disp:
            raise RuntimeError("Nenhum recalculador: instale o Excel (+ pywin32) ou o LibreOffice.")
        return disp[0]
    if preferido not in disp:
        raise RuntimeError(f"Recalculador {preferido!r} não disponível nesta máquina (disponíveis: {disp or 'nenhum'}).")
    return preferido


def _recalcular_excel(arquivos, saida):
    import pythoncom
    import win32com.client
    pythoncom.CoInitialize()
    # DispatchEx = instância separada: não mexe num Excel que o usuário tenha aberto
    app = win32com.client.DispatchEx("Excel.Application")
    try:
        app.Visible = False
        app.DisplayAlerts = False
        app.ScreenUpdating = False
        app.EnableEvents = False
        for arq in arquivos:
            origem = os.path.abspath(arq)
            destino = os.path.abspath(os.path.join(saida, os.path.basename(arq)))
            wb = app.Workbooks.Open(origem, UpdateLinks=0, ReadOnly=True)
            try:
                app.CalculateFull()
                if os.path.exists(destino):
                    os.remove(destino)
                wb.SaveAs(destino, FileFormat=51)  # 51 = xlOpenXMLWorkbook (.xlsx)
            finally:
                wb.Close(SaveChanges=False)
    finally:
        app.Quit()
        del app
        pythoncom.CoUninitialize()


def _recalcular_libreoffice(arquivos, saida):
    subprocess.run([_soffice(), "--headless", "--calc", "--convert-to", "xlsx", "--outdir", saida] + list(arquivos),
                   check=True, capture_output=True)


def recalcular(arquivos, saida, preferido="auto"):
    """Recalcula `arquivos` e grava as cópias (mesmo nome) em `saida`. Devolve o recalculador usado."""
    os.makedirs(saida, exist_ok=True)
    usado = escolher(preferido)
    if usado == "excel":
        _recalcular_excel(arquivos, saida)
    else:
        _recalcular_libreoffice(arquivos, saida)
    return usado
