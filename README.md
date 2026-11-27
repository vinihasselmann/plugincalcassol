# Plugin de Dimensionamento Cassol — Revit

Dimensionamento automático de pré-moldados Cassol (vigas → lajes → pilares) a partir do modelo Revit,
substituindo as planilhas Excel.

**Comece por:** `CLAUDE.md` (contexto) → `PROMPTS.md` (roteiro passo a passo).

```
CLAUDE.md                 contexto permanente para o Claude Code
PROMPTS.md                roteiro de implementação (etapas 0–10)
docs/                     contexto, mapeamento da planilha, regras, catálogo, pendências, arquitetura
engine/                   implementação de referência em Python (validada contra o Excel)
  vpl_engine.py           motor VP-L (réplica da planilha)
  vpl_otimizador.py       otimizador de armadura + troca de seção
  catalogo_secoes.json    catálogo de seções Cassol (do DWG)
tests/
  test_vpl.py             pytest (46 testes)
  validar_excel.py        regenera casos golden recalculando a planilha no LibreOffice
  gerar_golden_otimizador.py
  golden/                 vpl_casos.json, otimizador_casos.json
referencias/              planilha VP-L original, DWG e PDF de seções, renders das pranchas
```

Ambiente novo: .NET SDK ≥ 8, Python ≥ 3.12 e Revit 2025.
```
python -m venv .venv
.venv\Scripts\python -m pip install -r requirements.txt
.uild.ps1            # build + testes + instala o add-in (Revit fechado)
```
Pastas que **não** vão para o git (copiar à mão entre computadores): `rvt-exemplo/`, `calcvigas-main/`, `CassolPreCalc/`.

Rodar testes: `.venv\Scripts\python -m pytest tests -q` e `dotnet test src -c Release`

Exemplo rápido:
```python
import sys; sys.path.insert(0, "engine")
from vpl_engine import EntradaVPL
from vpl_otimizador import dimensionar, resumo
print(resumo(dimensionar(EntradaVPL(vao=9.61, laje="LP20", bw=40, bf=20, h=65))))
```
