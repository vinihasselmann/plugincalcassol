"""Gera a planilha da viga calha J — `referencias/VIGA 00 - VPJ 00X00.xlsx` (etapa CL1, docs/18-plano-VPJ.md) — a partir de uma
CÓPIA da planilha da L (`referencias/VIGA_00 - VPL_00X00.xlsx`, que NÃO é alterada), pelo próprio Excel (COM): mantém o
padrão da L (formatação, nomes definidos, validações, logo, todas as fórmulas de protensão/ELS/ELU/cisalhamento/taxas).

Diferenças (todas listadas em docs/02-planilha-VPJ.md):
  - aba "VP-L" → "VP-J"; desenho da seção da L (D2:H31) → seção cotada da calha J60-40x60 (referencias/vpj_secao_J60-40x60.png);
  - bloco da calha J37:L46 (canal, lado maior, água; capa das lajes K43; cargas distribuídas SC-G1/SC-G2/SC-Q K44:K46);
  - C30 bf = bw − largura média do canal; C40 lp = profundidade do canal; capa 0 e b.capa 0;
  - bloco "LAJE APOIADA" → "LAJES APOIADAS": linha 39 = lado esquerdo (como na L), linha 41 = lado direito (nova), modelo
    LP ou 0 (tabela de lajes O37:Q43 da L, com a linha 0); E39/E41 = (capa das lajes + 1)·25 — lajes só como CARGA;
  - C75 PP.Viga + parede mais alta do lado maior (J); C77/C78/E78/C79 = soma dos dois lados + SC; C79 + água no canal;
  - C54 bf.eq = bf (sem a junta +2 e sem o fator da capa da L — as paredes são do concreto da viga).
  J1 (2026-12-09, docs/20): a cobertura W (telha, lados, vão da terça…) saiu da J — a reação da W entra pelas SC.

Uso: python tests/gerar_planilha_vpj.py   (Excel 16 instalado; instância separada, não mexe num Excel aberto)
"""
import os
import sys

AQUI = os.path.dirname(os.path.abspath(__file__))
RAIZ = os.path.normpath(os.path.join(AQUI, ".."))
ORIGEM = os.path.join(RAIZ, "referencias", "VIGA_00 - VPL_00X00.xlsx")
DESTINO = os.path.join(RAIZ, "referencias", "VIGA 00 - VPJ 00X00.xlsx")
IMAGEM = os.path.join(RAIZ, "referencias", "vpj_secao_J60-40x60.png")

# (célula, valor ou fórmula) — fórmulas em inglês (Range.Formula)
VALORES = [
    # seção: J60-40x60 do Paletrans (h = lado MENOR — QC1)
    ("C29", 40), ("C30", "=bw-(K38+K39)/2"), ("C31", 0), ("C32", 60), ("C33", 0),
    ("C3", 10.99),
    # lajes apoiadas dos dois lados (só carga): linha 39 = esquerda (a da L), linha 41 = direita (nova, mesmo formato)
    ("C37", "LAJES APOIADAS AO LONGO DA CALHA"),
    ("B39", "ESQ."), ("E39", "=(K43+1)*25"),
    ("C40", "=K40"),
    ("B41", "DIR."), ("C41", 0), ("D41", "=VLOOKUP(C41,O37:Q43,2)"), ("E41", "=(K43+1)*25"),
    ("F41", 0), ("G41", 0), ("H41", 0),
    # cargas
    ("C54", "=bf"),
    ("C75", "=2.5*(ac+(K41-h)*(bw-K38)/2)/100^2"),
    ("C77", "=(D39*H39+D41*H41)/2000+C75+K44"),
    ("C78", "=((E39+F39)*H39+(E41+F41)*H41)/2000+C48+2.5*a.sup/100^2+K45"),
    ("E78", "=(E39*H39+E41*H41)/2000+2.5*a.sup/100^2"),
    ("C79", "=(G39*H39+G41*H41)/2000+K42/100^2+K46"),
    # bloco da calha e das cargas
    ("J37", "CALHA E CARGAS"),
    ("J38", "Larg. topo canal"), ("K38", 24), ("L38", "cm"),
    ("J39", "Larg. fundo canal"), ("K39", 22), ("L39", "cm"),
    ("J40", "Profund. canal"), ("K40", 18), ("L40", "cm"),
    ("J41", "h lado maior"), ("K41", 60), ("L41", "cm"),
    ("J42", "A.canal (água)"), ("K42", "=(K38+K39)/2*K40"), ("L42", "cm²"),
    ("J43", "Capa das lajes"), ("K43", 5), ("L43", "cm"),
    ("J44", "SC-G1 (permanente)"), ("K44", 0), ("L44", "tf/m"),
    ("J45", "SC-G2 (perm. pós)"), ("K45", 0), ("L45", "tf/m"),
    ("J46", "SC-Q (acidental)"), ("K46", 0), ("L46", "tf/m"),
]
LIMPAR = []
ENTRADAS = ["C41", "F41", "G41", "H41", "K38", "K39", "K40", "K41", "K43", "K44", "K45", "K46"]
RESULTADOS = ["C30", "C40", "D41", "E41", "K42"]
ROTULOS = [f"J{r}" for r in range(38, 47)] + ["B39", "B41"]
UNIDADES = [f"L{r}" for r in range(38, 47)]


def _copiar_sem_protecao(origem, destino):
    """Cópia da planilha da L sem <sheetProtection>/<workbookProtection> (protegida com senha desconhecida — o Excel não deixa
    editar). Só a CÓPIA; a planilha da L não é tocada."""
    import re
    import zipfile
    with zipfile.ZipFile(origem) as zi, zipfile.ZipFile(destino, "w", zipfile.ZIP_DEFLATED) as zo:
        for item in zi.infolist():
            dados = zi.read(item.filename)
            if item.filename in ("xl/workbook.xml",) or item.filename.startswith("xl/worksheets/sheet"):
                txt = dados.decode("utf-8")
                txt = re.sub(r"<(sheetProtection|workbookProtection)[^>]*/>", "", txt)
                dados = txt.encode("utf-8")
            zo.writestr(item, dados)


def main():
    import pythoncom
    import win32com.client
    if os.path.exists(DESTINO):
        os.remove(DESTINO)
    _copiar_sem_protecao(ORIGEM, DESTINO)
    pythoncom.CoInitialize()
    app = win32com.client.DispatchEx("Excel.Application")
    app.Visible = False
    app.DisplayAlerts = False
    try:
        wb = app.Workbooks.Open(DESTINO)
        ws = wb.Worksheets("VP-L")
        ws.Name = "VP-J"                               # os nomes definidos acompanham
        # formatos no padrão da L: entrada = C29, resultado = C35, rótulo = B29, unidade = D29, título = C37
        for alvo, fonte in [(ENTRADAS, "C29"), (RESULTADOS, "C35"), (ROTULOS, "B29"), (UNIDADES, "D29"),
                            (["J37"], "C37"), (["O37:Q37"], "C38")]:
            for a in alvo:
                ws.Range(fonte).Copy()
                ws.Range(a).PasteSpecial(-4122)       # xlPasteFormats
        app.CutCopyMode = False
        for a in LIMPAR:
            ws.Range(a).ClearContents()
        for cel, v in VALORES:
            try:
                if isinstance(v, str) and v.startswith("="):
                    ws.Range(cel).Formula = v
                else:
                    ws.Range(cel).Value = v
            except Exception as ex:
                raise RuntimeError(f"{cel} = {v!r}: {ex}") from ex
        # validação do modelo da laje direita = a da esquerda (tabela de lajes da L, com a linha 0)
        for cel, lista in [("C41", "=$O$37:$O$43")]:
            dv = ws.Range(cel).Validation
            dv.Delete()
            dv.Add(3, 1, 1, lista)                    # xlValidateList
        # desenho: troca a seção da L pela seção da calha (mesma posição/tamanho)
        for i in range(ws.Shapes.Count, 0, -1):
            s = ws.Shapes(i)
            if s.Type in (13, 3, 1):                  # picture / embedded / autoshape
                left, top, w, h = s.Left, s.Top, s.Width, s.Height
                if s.TopLeftCell.Address.replace("$", "") in ("D2", "E2"):
                    s.Delete()
                    pic = ws.Shapes.AddPicture(IMAGEM, False, True, left, top, -1, -1)
                    pic.LockAspectRatio = True
                    if pic.Height > h:
                        pic.Height = h
                    if pic.Width > w:
                        pic.Width = w
        app.CalculateFull()
        ws.Protect("", True, True, True)              # protegida como a L (aba + estrutura), mas SEM senha (a da L não é conhecida)
        wb.Protect("", True)
        wb.Save()
        wb.Close(False)
    finally:
        app.Quit()
    print("gerada:", DESTINO)


if __name__ == "__main__":
    sys.exit(main())
