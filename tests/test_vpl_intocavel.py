"""Trava da regra inviolável do usuário (CLAUDE.md, 2026-11-26): a VP-L funciona e NÃO pode mudar.

Esclarecimento 2026-11-27: a regra vale para os MOTORES (motor, otimizador, catálogo, goldens, config da L) — esses
hashes nunca mudam sem aprovação. Arquivos de INTEGRAÇÃO (leitura/janelas/gravação Revit) podem mudar quando o
usuário pede, sem alterar o resultado da L: o hash é atualizado no mesmo commit, com o motivo anotado aqui e no CHANGELOG.

Falha se qualquer arquivo que define o resultado da viga L for alterado. Se uma mudança na L for
EXPLICITAMENTE aprovada pelo usuário, atualize o hash aqui no mesmo commit, citando a aprovação no CHANGELOG.
Hash do conteúdo com fins de linha normalizados (CRLF → LF), para valer nos dois computadores.
"""
import hashlib
import os

import pytest

RAIZ = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))

HASHES = {
    # preenchido em 2026-11-27 a partir do commit 94dc7bd (VP-L validada, etapas 1–7)
    "engine/vpl_engine.py": "393fbea8e42d60ffb787bae8acc8d72e651a535d52e4997ca2e5732b3203949a",
    "engine/vpl_otimizador.py": "35b7896b046e27afce69436e87288b42ce0656515e63fcc198343637e7b22fb3",   # 2026-12-07 (J112 dispensada em todas as vigas, 2 cord. sup. fixas — decisão do usuário)
    "engine/catalogo_secoes.json": "81c486dabc801678d2e0db20cfbd16b2a2677c531102d6067919390af29bea6f",
    "tests/golden/vpl_casos.json": "4dc1e9bad29bb741303156c86fad8fc5d8acbcc13c12f33d3d960993a4e741a1",
    "tests/golden/vpl_motor_completo.json": "0b9e323b6f4ac798305ac0cc2a9427aca69f5a65963d1e14860825c0fc124acd",   # 2026-12-07 (J112 dispensada em todas as vigas, 2 cord. sup. fixas — decisão do usuário)
    "tests/golden/otimizador_casos.json": "f4123a0a900735ac4010b067cc8db5922fcdca91af1ebf0b433cd203760f9dbb",   # 2026-12-07 (J112 dispensada em todas as vigas, 2 cord. sup. fixas — decisão do usuário)
    "config/padroes_projeto.json": "4a59c7327053c644729d23a723fccb78e0b3300a5c03264c872fa0f42d3f5d26",
    "config/mapeamento_parametros.json": "93b92f2c9e2646a8610a93081bec6e462b584834a04b638c67ffbe3c386efe46",
    "src/Cassol.Dimensionamento.Core/Vigas/VPL/ConfigOtimizador.cs": "9ec7517f6966572434858fbd431290f0735f8f6c6c0e85939c4cc80376284372",   # 2026-12-07 (J112 dispensada em todas as vigas, 2 cord. sup. fixas — decisão do usuário)
    "src/Cassol.Dimensionamento.Core/Vigas/VPL/EntradaVPL.cs": "7f9d1380f6335bf545f2d05b8b853f68f5581e2004eac76e4763ad5f2734defd",
    "src/Cassol.Dimensionamento.Core/Vigas/VPL/MotorVPL.cs": "7ac3c5fa152ed9b2143343944a47b738dd6a3ab64520af26df437fd003254580",
    "src/Cassol.Dimensionamento.Core/Vigas/VPL/OtimizadorVPL.cs": "87efccf9b9c3f2ebe7f2751414ab67e09ac82c7fbe4df8976b05e159eef131c0",   # 2026-12-07 (J112 dispensada em todas as vigas, 2 cord. sup. fixas — decisão do usuário)
    "src/Cassol.Dimensionamento.Core/Vigas/VPL/ResultadoVPL.cs": "ddb64700058576fc47d101efae01e2b3460106327d80df3bf6c640adde43aa77",
    "src/Cassol.Dimensionamento.Core/Vigas/VPL/TabelasVPL.cs": "5c37b5bc63de6d2f966b88400c9325649355f131f7ea1d37aa3618b81cc631a0",
    "src/Cassol.Dimensionamento.Core/Catalogo/CatalogoSecoes.cs": "901f1bc59c8f5d76324ad1484e124bee36e08270f67f5a6d3263b513ef229567",
    # T7 (2026-11-27): leitura/janelas/gravação da L no Revit e no Core — também congelados (opção C, docs/06)
    "src/Cassol.Dimensionamento.Revit/Comandos/DimensionarVigasCmd.cs": "9fb02d2157219eeac42b996725dd4ab276d01cc399d68009ca77f36de2b2ee4a",
    "src/Cassol.Dimensionamento.Revit/Comandos/ConferirParametrosCmd.cs": "405189b988b634acb6043853addfab1fff04b854d6163f0c84e4ffe6f8bb4272",   # 2026-12-07 (capa livre, pedido explícito do usuário: trava 5/7/10 removida em L/T/I; só capa < 0 é inválida — capas 5/7/10 com resultado idêntico, goldens da L inalterados)
    "src/Cassol.Dimensionamento.Revit/Comandos/DiagnosticoLeituraCmd.cs": "5eb4e974a4a4014f1df333cb68580d6a6ba52a71c28127171e806ac16b2ead11",
    "src/Cassol.Dimensionamento.Revit/Escrita/GravadorResultados.cs": "52687e07c256ab9ade325c6e5a86194309e5c394f8016334c5aaef05ded2ad72",
    "src/Cassol.Dimensionamento.Revit/Leitura/DetectorPisos.cs": "2b23b344ac6f3965271f09096ea4c601611104f34fe75470acdf5f089dfa0457",
    "src/Cassol.Dimensionamento.Revit/Leitura/LeitorPisos.cs": "32390cb58b867b609f12afaf2885a7e74b1c8068ca020967a17d113d5523a12e",
    "src/Cassol.Dimensionamento.Revit/Leitura/LeitorVigas.cs": "242e5abf3d2994deb40efea9672ec2deef9a3a2fe776809d573cae350f6c3062",   # 2026-11-27: + parâmetro opcional modeloInteiro (padrão = comportamento original) — integração, não motor
    "src/Cassol.Dimensionamento.Revit/Leitura/RevitParametros.cs": "da2e0ac6ebfbd09b05c644babeeb4a0f8314e14f0e3c56475518f8e32ba37543",
    "src/Cassol.Dimensionamento.Revit/UI/Desenhos.cs": "dba8f8183ec678b393a1fe74f7539e2351052d69e1708a964cca2d75aa156986",
    "src/Cassol.Dimensionamento.Revit/UI/JanelaDimensionamento.xaml": "721746e604de97015b3892edd4964b92cc396c676da3d709a77942ef9d6b1e6c",
    "src/Cassol.Dimensionamento.Revit/UI/JanelaDimensionamento.xaml.cs": "5db412156e2b6d2b4a4afb103d6747e9934d4876e7b15f173f169cb8ac508ca2",
    "src/Cassol.Dimensionamento.Revit/UI/JanelaEntradas.xaml": "9b24d7470f377cc242a696e0be28ea4ce72f0ed3e316e551e65e81cad26047dd",
    "src/Cassol.Dimensionamento.Revit/UI/JanelaEntradas.xaml.cs": "c32f5a47718b183668de79091594d6e5736ae1d9852d27a926a622391b1b6fa8",
    "src/Cassol.Dimensionamento.Revit/UI/Mvvm.cs": "f2b7a1d64cb4b2fe8c5d2a029742f3a51a184eac6b8225e641a50f8ae0090f89",
    "src/Cassol.Dimensionamento.Revit/UI/VmDimensionamento.cs": "e822883f3d40948dfebfbafe8582958a965e044c2459caf8d9e877415923443b",   # 2026-12-03 (opção "Testar viga sem protensão", opção C aprovada pelo usuário): + caixa por marca/geral e chamada via SemProtensaoL.DimensionarGrupo (desligada ou marca que passa = DimensionadorGrupo intocado) — integração, não motor
    "src/Cassol.Dimensionamento.Revit/UI/VmEntradas.cs": "7519e3f9d64cb6b7477c8853c34a1b99121640225649dfc2aea7323c6629caab",   # 2026-12-03 (opção "Testar viga sem protensão", opção C aprovada pelo usuário): + caixa por marca/geral e chamada via SemProtensaoL.DimensionarGrupo (desligada ou marca que passa = DimensionadorGrupo intocado) — integração, não motor
    "src/Cassol.Dimensionamento.Core/Vigas/Leitura/AgrupadorVigas.cs": "0ef15696b115ad3d8c1da82765b20682a4171d2420b503f583d92242e674f19b",   # 2026-12-07 (capa livre, pedido explícito do usuário: trava 5/7/10 removida em L/T/I; só capa < 0 é inválida — capas 5/7/10 com resultado idêntico, goldens da L inalterados)
    "src/Cassol.Dimensionamento.Core/Vigas/Leitura/DadosLidos.cs": "58cd7c00df5ac36c2a313d959102d491b04026da14a79c3a00b93a47dac51c31",
    "src/Cassol.Dimensionamento.Core/Vigas/Leitura/DimensionadorGrupo.cs": "90a4e8e339368fa1a5132474125180d9c9de382b626768b7036153a4d6bf7ef3",
    "src/Cassol.Dimensionamento.Core/Vigas/Leitura/EntradasMarca.cs": "fce6b4ede3677a1419da7520bd3f6bb1b2fea1a1a893e46daa81620cab5ab143",   # 2026-12-03 (M1, aprovado pelo usuário): + campo b.capa digitável por marca (padrão da obra 0 = resultado idêntico) — integração, não motor
    "src/Cassol.Dimensionamento.Core/Vigas/Leitura/LimitesTaxas.cs": "806eb7b0d1c4b8abd470c016c5d1a25215f9ad67f14d6faf77480dcfab5a93ae",
    "src/Cassol.Dimensionamento.Core/Vigas/Leitura/PadroesProjeto.cs": "bee995233e2a110b846ce60a4c633f82c5c3c4be4d092103fc69b58d47c369ba",
    "src/Cassol.Dimensionamento.Core/Vigas/Leitura/ResumoResultado.cs": "51563dbe871fb20cb662bf0273379624f79ca6153a7015ac770a75adc217394a",
    "src/Cassol.Dimensionamento.Core/Vigas/Escrita/PlanoGravacao.cs": "f5526ec5d084cd3a8dffa24716aa7ef30dca822daa0bacd54a9b1b852b09545f",
    "src/Cassol.Dimensionamento.Core/Mapeamento/MapeamentoParametros.cs": "7297ef162cdfd8581c04bd38cd6632868a97646c22967be6996d64aa770a8bf8",
    "src/Cassol.Dimensionamento.Core/Mapeamento/Votacao.cs": "793a17d204852f91f71ab1f01397d197e502a623ac3d101c1241e18661171c40",
}


def _hash(rel):
    dados = open(os.path.join(RAIZ, rel), "rb").read().replace(b"\r\n", b"\n")
    return hashlib.sha256(dados).hexdigest()


@pytest.mark.parametrize("arquivo", sorted(HASHES))
def test_arquivo_vpl_intocado(arquivo):
    assert _hash(arquivo) == HASHES[arquivo], (
        f"{arquivo} mudou — a VP-L é intocável (CLAUDE.md). Só altere com aprovação explícita do usuário.")
