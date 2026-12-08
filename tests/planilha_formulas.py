"""Leitura e tradução de planilhas com fórmulas (etapa JC2) — ferramenta de geração, NÃO faz parte do motor.

- `Planilha`: fórmulas de um .xlsx, nomes definidos (o de escopo da aba vale antes do global; nomes ligados a arquivos
  externos `[1]…` ou `#REF!` dão erro), fecho de dependências das saídas e ordem topológica.
- `Tradutor`: fórmula Excel → expressão Python (subconjunto: + - * / ^ & comparações, %, IF/MIN/MAX/SUM/PI). Precedência do
  Excel: negação antes de `^` (-2^2 = 4), `^` associativo à esquerda.
Usado por tests/gerar_lp_nbr.py.
"""
import json, re, warnings
from collections import Counter
import openpyxl
from openpyxl.formula import Tokenizer
from openpyxl.utils import column_index_from_string as ci, get_column_letter as gl
warnings.filterwarnings("ignore")
REF = re.compile(r"^(?:'?(?P<s>[^'!]+)'?!)?\$?(?P<c1>[A-Z]{1,3})\$?(?P<r1>\d+)(?::\$?(?P<c2>[A-Z]{1,3})\$?(?P<r2>\d+))?$")
NOME = re.compile(r"^(?:'?(?P<s>[^'!]+)'?!)?(?P<n>[A-Za-z_][A-Za-z0-9_.]*)$")

class Planilha:
    def __init__(self, arq):
        self.wb = openpyxl.load_workbook(arq); self.wv = openpyxl.load_workbook(arq, data_only=True)
        self.calc = self.wb.worksheets[0].title
        self.glob = {n: d.attr_text for n, d in self.wb.defined_names.items()}
        self.loc = {ws.title: {n: d.attr_text for n, d in ws.defined_names.items()} for ws in self.wb.worksheets}

    def nome(self, n, aba, aba_ref=None):
        escopo = aba_ref or aba
        alvo = self.loc.get(escopo, {}).get(n) or self.glob.get(n)
        if alvo is None or '#REF' in alvo or alvo.startswith("'[") or alvo.startswith('['):
            raise ValueError(f"nome {n} (escopo {escopo}) inválido: {alvo}")
        return alvo

    def celulas(self, ref, aba):
        """Lista de (aba, endereço) de uma referência (célula, intervalo ou nome)."""
        r = ref.replace('$', '')
        m = REF.match(r)
        if not m:
            mn = NOME.match(r)
            if not mn: raise ValueError(f"ref? {ref}")
            alvo = self.nome(mn['n'], aba, mn['s'])
            return self.celulas(alvo, aba)
        s = m['s'] or aba
        c1, r1 = ci(m['c1']), int(m['r1'])
        c2, r2 = (ci(m['c2']), int(m['r2'])) if m['c2'] else (c1, r1)
        return [(s, f"{gl(c)}{rr}") for rr in range(min(r1, r2), max(r1, r2) + 1) for c in range(min(c1, c2), max(c1, c2) + 1)]

    def formula(self, s, a):
        v = self.wb[s][a].value
        return v if isinstance(v, str) and v.startswith('=') else None

    def precedentes(self, s, a):
        f = self.formula(s, a)
        if f is None: return []
        out = []
        for t in Tokenizer(f).items:
            if t.type == 'OPERAND' and t.subtype == 'RANGE': out += self.celulas(t.value, s)
        return out

    def fecho(self, saidas):
        vis, pilha = set(), list(saidas)
        while pilha:
            x = pilha.pop()
            if x in vis: continue
            vis.add(x); pilha += self.precedentes(*x)
        return vis

    def ordem(self, celulas):
        """Ordem topológica das fórmulas."""
        feito, saida = set(), []
        def visita(x, prof=0):
            if x in feito: return
            feito.add(x)
            for p in self.precedentes(*x): visita(p, prof + 1)
            if self.formula(*x): saida.append(x)
        import sys; sys.setrecursionlimit(10000)
        for x in sorted(celulas): visita(x)
        return saida

    def rotulo(self, s, a):
        ws = self.wb[s]; m = re.match(r"([A-Z]+)(\d+)", a); r = int(m[2]); c = ci(m[1])
        for cc in range(c - 1, 0, -1):
            v = ws.cell(r, cc).value
            if isinstance(v, str) and not v.startswith('=') and v.strip(): return v.strip()
        return ""


ALIAS = {"Geral": "G", "Calculo de Flechas": "F", "OBS": "O"}
def chave(p, s, a):
    return f"{'C' if s == p.calc else ALIAS[s]}!{a}"

PREC_IN = {'=': 1, '<>': 1, '<': 1, '>': 1, '<=': 1, '>=': 1, '&': 2, '+': 3, '-': 3, '*': 4, '/': 4, '^': 5}

class Tradutor:
    """lang = "py" (Python) ou "cs" (C#: mesmos nomes de funções auxiliares — _pot, _ig, _vf, _min…; IF → ?:)."""
    def __init__(self, p, s, lang="py"):
        self.p, self.s, self.cs = p, s, lang == "cs"
    def traduz(self, f):
        self.t = [x for x in Tokenizer(f).items if x.type != 'WHITE-SPACE']
        self.i = 0
        e = self.expr(0)
        assert self.i == len(self.t), f"sobrou {self.t[self.i:]} em {f}"
        return e
    def ve(self): return self.t[self.i] if self.i < len(self.t) else None
    def come(self):
        x = self.t[self.i]; self.i += 1; return x
    def expr(self, mn):
        esq = self.prefixo()
        while True:
            x = self.ve()
            if x is None: break
            if x.type == 'OPERATOR-POSTFIX' and x.value == '%':
                self.come(); esq = f"({esq} / 100.0)"; continue
            if x.type != 'OPERATOR-INFIX': break
            op = x.value; pr = PREC_IN[op]
            if pr < mn: break
            self.come()
            dir_ = self.expr(pr + 1)
            cmp = {'=': 'ig', '<>': 'df', '<': 'lt', '>': 'gt', '<=': 'le', '>=': 'ge'}
            if op in cmp:
                esq = f"_{cmp[op]}({esq}, {dir_})"          # erro (NaN) num operando → erro (como o Excel)
            else:
                esq = {'^': f"_pot({esq}, {dir_})", '&': f"_cat({esq}, {dir_})"}.get(op, f"({esq} {op} {dir_})")
        return esq
    def prefixo(self):
        x = self.ve()
        if x.type == 'OPERATOR-PREFIX':
            self.come(); o = self.prefixo()          # Excel: negação antes de ^
            return f"(-{o})" if x.value == '-' else o
        return self.primario()
    def primario(self):
        x = self.come()
        if x.type == 'PAREN' and x.subtype == 'OPEN':
            e = self.expr(0); y = self.come(); assert y.type == 'PAREN' and y.subtype == 'CLOSE'; return f"({e})"
        if x.type == 'OPERAND':
            if x.subtype == 'NUMBER': return repr(float(x.value))
            if x.subtype == 'TEXT':
                t = x.value[1:-1].replace('""', '"')
                return json.dumps(t, ensure_ascii=False) if self.cs else repr(t)     # literal C# = literal JSON aqui
            if x.subtype == 'LOGICAL':
                vf = x.value.upper() == 'TRUE'
                return ('V.Verdadeiro' if vf else 'V.Falso') if self.cs else ('True' if vf else 'False')
            if x.subtype == 'RANGE':
                cs = self.p.celulas(x.value, self.s)
                ks = [chave(self.p, s, a) for s, a in cs]
                if len(ks) == 1: return f'v("{ks[0]}")'
                itens = ", ".join(f'v("{k}")' for k in ks)
                return f"new V[] {{ {itens} }}" if self.cs else f"[{itens}]"
            raise ValueError(f"operando {x}")
        if x.type == 'FUNC' and x.subtype == 'OPEN':
            nome = x.value[:-1].upper(); args = []
            if not (self.ve().type == 'FUNC' and self.ve().subtype == 'CLOSE'):
                while True:
                    args.append(self.expr(0))
                    y = self.come()
                    if y.type == 'SEP' and y.subtype == 'ARG': continue
                    assert y.type == 'FUNC' and y.subtype == 'CLOSE', y; break
            else: self.come()
            if nome == 'IF':
                falso = 'V.Falso' if self.cs else 'False'
                a = args + [falso] * (3 - len(args))
                return f"(_vf({a[0]}) ? (V)({a[1]}) : (V)({a[2]}))" if self.cs else f"({a[1]} if _vf({a[0]}) else {a[2]})"
            if nome in ('MIN', 'MAX', 'SUM'): return f"_{nome.lower()}({', '.join(args)})"
            if nome == 'PI': return "Math.PI" if self.cs else "math.pi"
            raise ValueError(f"função {nome}")
        raise ValueError(f"token {x.type} {x.subtype} {x.value}")
