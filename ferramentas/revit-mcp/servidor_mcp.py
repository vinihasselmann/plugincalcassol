"""Servidor MCP próprio da Cassol para o Revit (stdio) — fala com o add-in Cassol.RevitMcp.

O add-in, ao abrir o Revit, escreve %AppData%\\Cassol\\RevitMcp\\config.json (porta + token) e escuta só
em 127.0.0.1. Este servidor lê esse arquivo a cada chamada (o Revit pode ter sido reaberto) e repassa
o pedido. Escritas abrem confirmação Sim/Não no Revit e são desfazíveis com Ctrl+Z.

Registrado no .mcp.json da raiz do projeto. Requer: pip install -r ferramentas/revit-mcp/requirements.txt
"""
import json
import os
import socket

from mcp.server.mcpserver import MCPServer

CONFIG = os.path.join(os.environ.get("APPDATA", ""), "Cassol", "RevitMcp", "config.json")

mcp = MCPServer(
    "cassol-revit",
    instructions=(
        "Acesso ao Revit aberto, via add-in próprio Cassol.RevitMcp. Leitura é livre; "
        "definir_parametro e trocar_tipo abrem confirmação no Revit (o usuário pode recusar — não insista). "
        "Unidades de comprimento retornadas em cm (localizacao, camadas_piso); 'valor' dos parâmetros vem "
        "formatado na unidade do projeto e 'interno' em unidades internas do Revit (pés)."
    ),
)


def _chamar(ferramenta: str, args: dict | None = None, prazo: float = 150.0) -> dict:
    try:
        cfg = json.load(open(CONFIG, encoding="utf-8"))
    except FileNotFoundError:
        return {"ok": False, "erro": "Revit fechado ou add-in Cassol.RevitMcp não carregado "
                                     f"(não achei {CONFIG}). Abra o Revit 2025."}
    pedido = json.dumps({"token": cfg["token"], "ferramenta": ferramenta, "args": args or {}}, ensure_ascii=False)
    try:
        with socket.create_connection(("127.0.0.1", int(cfg["porta"])), timeout=prazo) as s:
            s.sendall(pedido.encode("utf-8") + b"\n")
            dados = b""
            while not dados.endswith(b"\n"):
                parte = s.recv(1 << 16)
                if not parte:
                    break
                dados += parte
    except OSError as e:
        return {"ok": False, "erro": f"sem conexão com o Revit na porta {cfg.get('porta')}: {e}. O Revit está aberto?"}
    return json.loads(dados.decode("utf-8"))


@mcp.tool()
def revit_contexto() -> dict:
    """Versão do Revit, modelo ativo, caminho, vista ativa, nº de selecionados e documentos abertos."""
    return _chamar("contexto")


@mcp.tool()
def revit_selecao(limite: int = 200) -> dict:
    """Elementos selecionados no Revit (id, categoria, família, tipo)."""
    return _chamar("selecao", {"limite": limite})


@mcp.tool()
def revit_listar_elementos(categoria: str, familia_contem: str = "", tipo_contem: str = "",
                           apenas_vista_ativa: bool = False, limite: int = 500) -> dict:
    """Lista instâncias de uma categoria ('vigas', 'pisos', 'pilares', 'paredes' ou OST_*), com filtro
    opcional por trecho do nome da família/tipo. Traz também a contagem por família:tipo."""
    return _chamar("listar_elementos", {"categoria": categoria, "familia_contem": familia_contem,
                                        "tipo_contem": tipo_contem, "apenas_vista_ativa": apenas_vista_ativa,
                                        "limite": limite})


@mcp.tool()
def revit_parametros(id: int, incluir_tipo: bool = True) -> dict:
    """Todos os parâmetros de instância (e do tipo) de um elemento: nome, valor, storage, somente leitura,
    compartilhado, valor interno e unidade."""
    return _chamar("parametros", {"id": id, "incluir_tipo": incluir_tipo})


@mcp.tool()
def revit_listar_tipos(familia: str) -> dict:
    """Tipos (FamilySymbol) de uma família pelo nome exato, com id e nº de instâncias."""
    return _chamar("listar_tipos", {"familia": familia})


@mcp.tool()
def revit_camadas_piso(id: int) -> dict:
    """Camadas (função, material, espessura em cm) de um Piso ou tipo de Piso."""
    return _chamar("camadas_piso", {"id": id})


@mcp.tool()
def revit_localizacao(id: int) -> dict:
    """Linha de locação (início/fim/comprimento) ou ponto, e bounding box, em cm."""
    return _chamar("localizacao", {"id": id})


@mcp.tool()
def revit_selecionar(ids: list[int]) -> dict:
    """Seleciona elementos na tela do Revit (não altera o modelo)."""
    return _chamar("selecionar", {"ids": ids})


@mcp.tool()
def revit_definir_parametro(id: int, parametro: str, valor: str, no_tipo: bool = False) -> dict:
    """ESCRITA (pede confirmação no Revit): define um parâmetro da instância, ou do tipo com no_tipo=True.
    Números são interpretados na unidade de exibição do projeto (ex.: '75' cm se o projeto usa cm)."""
    return _chamar("definir_parametro", {"id": id, "parametro": parametro, "valor": valor, "no_tipo": no_tipo},
                   prazo=660)


@mcp.tool()
def revit_trocar_tipo(ids: list[int], tipo_id: int) -> dict:
    """ESCRITA (pede confirmação no Revit): troca o tipo dos elementos para tipo_id."""
    return _chamar("trocar_tipo", {"ids": ids, "tipo_id": tipo_id}, prazo=660)


if __name__ == "__main__":
    mcp.run("stdio")
