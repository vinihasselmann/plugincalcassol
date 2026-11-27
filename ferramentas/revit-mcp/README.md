# Cassol RevitMcp — ponte MCP própria entre o Claude Code e o Revit 2025

Criada em 2026-11-27. **Regra do usuário: nunca usar o Fluxor nem a porta de nenhum plugin de terceiro**
para acessar o Revit — só esta ponte.

## Peças
| Arquivo | O que é |
|---|---|
| `Cassol.RevitMcp/` | add-in do Revit (net8.0-windows). Sobe um servidor TCP **só em 127.0.0.1** (porta 48731, ou a próxima livre) com **token aleatório** a cada abertura do Revit; grava porta/token em `%AppData%\Cassol\RevitMcp\config.json`. Pedidos rodam na thread do Revit (ExternalEvent). |
| `Cassol.RevitMcp.addin` | manifesto (instalado em `%AppData%\Autodesk\Revit\Addins\2025\`) |
| `servidor_mcp.py` | servidor MCP (stdio, SDK `mcp` 2.x) que o Claude Code inicia; lê o config.json e repassa |
| `.mcp.json` (raiz do projeto) | registra o servidor `cassol-revit` para o Claude Code |
| `instalar.ps1` | build + instalação do add-in + SDK MCP no `.venv` |

**Independente do add-in de dimensionamento** (`src/`, `build.ps1`): não referencia nada dele e não muda
nenhum resultado da viga L.

## Ferramentas
Leitura: `revit_contexto`, `revit_selecao`, `revit_listar_elementos` (vigas/pisos/pilares/paredes/OST_*),
`revit_parametros` (instância + tipo), `revit_listar_tipos`, `revit_camadas_piso`, `revit_localizacao` (cm),
`revit_selecionar` (só seleção na tela).

Escrita (decisão do usuário: leitura + escrita **com confirmação**): `revit_definir_parametro`,
`revit_trocar_tipo`. Cada uma abre um TaskDialog Sim/Não no Revit (padrão **Não**) e roda numa
Transaction "Claude (MCP): …" — desfazível com Ctrl+Z.

## Instalar (em cada computador)
1. Feche o Revit.
2. `.\ferramentas\revit-mcp\instalar.ps1` (na raiz do projeto; precisa do `.venv`).
3. Abra o Revit 2025 e reinicie a sessão do Claude Code; aprove o servidor `cassol-revit` quando pedir
   (ou `/mcp` para conferir).

## Segurança
- Escuta só em loopback; token novo a cada abertura do Revit, guardado no perfil do usuário.
- Nenhuma ferramenta apaga elementos, salva o arquivo ou executa código arbitrário.
