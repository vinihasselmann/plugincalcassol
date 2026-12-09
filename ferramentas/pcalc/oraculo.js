// Oráculo do P-Calc 1.4 (fase PI2a — docs/21, docs/02-pcalc.md).
// Roda o cálculo do próprio P-Calc (classes do jar), sem abrir janela, para uma lista de casos, e grava JSON.
// Uso: jjs -cp ferramentas/pcalc-local/pcalc.jar ferramentas/pcalc/oraculo.js -- casos.json saida.json
//
// Caso (JSON):
//   { "id": "...",
//     "arquivo": "referencias/P1"           // opcional: projeto salvo do P-Calc (entradas lidas dele; recalcula)
//     "config": { "fck": 0.5, ... },        // sobrescreve campos do DadosConfig (nomes do P-Calc)
//     "secao": { "hx": 60, "hy": 60, "vinculacao": 1, "l": 1518 },   // só Retangular (pilares Cassol)
//     "armacao": { "nx": 5, "ny": 5, "dL": 5, "fi": 2.5 }            // como a tela "Armação" (JFrameArmacao1)
//       ou "barras": [[x, y, As, fi], ...]                            // como "Por coordenadas"
//     "esforcos": [[N, MxTopo, MyTopo, MxBase, MyBase], ...],         // tf, tf·m, característicos
//     "modo": "verificar" | "dimensionar" }
// "verificar" = JFramePrincipal.verifica(); "dimensionar" = new Dimensiona(dados) (o exe tem versaoFull = false,
// mas a classe roda igual).

var Dados = Java.type("pcalc.Dados");
var ArrayList = Java.type("java.util.ArrayList");
var DoubleArr = Java.type("double[]");
var Files = Java.type("java.nio.file.Files");
var Paths = Java.type("java.nio.file.Paths");
var JString = Java.type("java.lang.String");

function campo(o, n) { var f = o.getClass().getDeclaredField(n); f.setAccessible(true); return f; }
function F(o, n) { return campo(o, n).get(o); }
function setF(o, n, v) {
    var f = campo(o, n), t = f.getType().getName();
    if (t === "int") f.setInt(o, v | 0);
    else if (t === "double") f.setDouble(o, Number(v));
    else if (t === "boolean") f.setBoolean(o, !!v);
    else if (t === "[D") f.set(o, Java.to(v, "double[]"));
    else if (t === "[Z") f.set(o, Java.to(v, "boolean[]"));
    else f.set(o, v);
}
// Java -> JS (arrays, listas, números). Números saem com a representação mais curta que volta ao mesmo double.
function J(x) {
    if (x === null || x === undefined) return null;
    if (typeof x === "number" || typeof x === "boolean" || typeof x === "string") return x;
    var c = x.getClass();
    if (c.isArray()) {
        var n = java.lang.reflect.Array.getLength(x), r = [];
        for (var i = 0; i < n; i++) r.push(J(java.lang.reflect.Array.get(x, i)));
        return r;
    }
    if (x instanceof java.util.List) { var r2 = []; for (var k = 0; k < x.size(); k++) r2.push(J(x.get(k))); return r2; }
    if (x instanceof java.lang.Number) return x.doubleValue();
    if (x instanceof java.lang.Boolean) return x.booleanValue();
    return String(x);
}
function num(v) { // JSON não tem Infinity/NaN
    if (typeof v === "number" && !isFinite(v)) return String(v);
    if (v instanceof Array) return v.map(num);
    return v;
}

// --- montagem das entradas ------------------------------------------------------------------------------
function secaoRetangular(d, s) {
    var sec = d.secao, hx = Number(s.hx), hy = Number(s.hy), vinc = s.vinculacao | 0;
    // mesma conta da JFrameSecao (tela "Geometria")
    var areaAc = hx * hy, xm = hx / 2.0, ym = hy / 2.0;
    var iy = hy * hx * hx * hx / 12.0, ix = hx * hy * hy * hy / 12.0;
    var l = 0.0, lFlamb = 0.0;
    if (vinc != 0) { lFlamb = l = Number(s.l); if (vinc == 2) lFlamb = 2.0 * l; }
    var lambdaX = java.lang.Math.round(lFlamb / Math.sqrt(ix / areaAc)) | 0;
    var lambdaY = java.lang.Math.round(lFlamb / Math.sqrt(iy / areaAc)) | 0;
    sec.setTipoVinculacao(vinc); sec.setTipoSecao("Retangular");
    sec.setHx(hx); sec.setHy(hy); sec.setXm(xm); sec.setYm(ym); sec.setIX(ix); sec.setIY(iy);
    sec.setAreaAc(areaAc); sec.setLambdaX(lambdaX); sec.setLambdaY(lambdaY);
    sec.setLambdaMax(Math.max(lambdaX, lambdaY)); sec.setL(l);
}
function armacaoTela(d, a) { // JFrameArmacao1.atualizaSecao (retangular)
    var nx = a.nx | 0, ny = a.ny | 0, dL = Number(a.dL), fi = Number(a.fi);
    var hx = d.secao.getHx(), hy = d.secao.getHy(), asfi = Math.PI * Math.pow(fi, 2.0) / 4.0;
    var lista = new ArrayList(), i;
    function add(x, y) { lista.add(Java.to([x, y, asfi, fi], "double[]")); }
    for (i = 0; i < nx; ++i) add(dL + (hx - 2.0 * dL) / (nx - 1) * i, dL);
    for (i = 1; i < ny - 1; ++i) {
        add(dL, dL + (hy - 2.0 * dL) / (ny - 1) * i);
        add(hx - dL, dL + (hy - 2.0 * dL) / (ny - 1) * i);
    }
    for (i = 0; i < nx; ++i) add(dL + (hx - 2.0 * dL) / (nx - 1) * i, hy - dL);
    var area = 0.0; for (i = 0; i < lista.size(); i++) area += lista.get(i)[2];
    d.armacao.setListaAsProvisorio(new ArrayList());
    d.armacao.setListaAs(lista); d.armacao.setNx(nx); d.armacao.setNy(ny);
    d.armacao.setDL(dL); d.armacao.setFi(fi); d.armacao.setAreaAs(area);
}
function barras(d, b) {
    var lista = new ArrayList(), area = 0.0;
    for (var i = 0; i < b.length; i++) { lista.add(Java.to(b[i].map(Number), "double[]")); area += Number(b[i][2]); }
    d.armacao.setListaAsProvisorio(new ArrayList());
    d.armacao.setListaAs(lista); d.armacao.setAreaAs(area);
}
function esforcos(d, e) {
    var lista = new ArrayList();
    for (var i = 0; i < e.length; i++) lista.add(Java.to(e[i].map(Number), "double[]"));
    d.esforcos.setListaEsforcos(lista);
}

// --- cálculo (mesma ordem do programa) --------------------------------------------------------------------
function verificar(d) { // JFramePrincipal.verifica()
    d.erros.iniciarErros(d.esforcos.getListaEsforcos().size());
    new (Java.type("pcalc.DiscretizaSecao"))(d);
    new (Java.type("pcalc.CurvaMr"))(d);
    new (Java.type("pcalc.CalculaMomCurv"))(d);
    new (Java.type("pcalc.CalculaEsforcos"))(d);
    new (Java.type("pcalc.CalculaFs"))(d);
    new (Java.type("pcalc.CalculaFsMomentoMin"))(d);
}

function erros(d, n) {
    var r = [];
    for (var i = 0; i < n; i++)
        r.push([J(d.erros.getListaErroNrd(i)), J(d.erros.getLista2Ord(i)), J(d.erros.getLista2OrdMmin(i))]);
    return r;
}

function saidaVerificar(d) {
    var res = d.resultados, esf = J(F(res, "esforcos"));
    return {
        nsd: esf[0], msxd: esf[1], msyd: esf[2], msxd2: esf[3], msyd2: esf[4], fs: esf[5], teta: esf[6],
        momentoMin: J(F(res, "momentoMin")),
        fsMin: res.getFsMin(), combFsMin: res.getCombFsMin(),
        eiSecX1: J(F(res, "eiSecX1")), eiSecX2: J(F(res, "eiSecX2")),
        eiSecY1: J(F(res, "eiSecY1")), eiSecY2: J(F(res, "eiSecY2")),
        curvasMr: J(F(res, "curvasMr")),
        erros: erros(d, d.esforcos.getListaEsforcos().size())
    };
}

function saidaDimensionar(d) {
    var res = d.resultados, ra = F(res, "resultadoAs"), r = [];
    for (var i = 0; i < ra.length; i++) {
        var l = ra[i];
        r.push({ barras: J(l[0]), fi: J(l[1]), nLadoX: J(l[2]), nLadoY: J(l[3]), dl: J(l[4]), obs: J(l[5]) });
    }
    return { opcoes: r, iCustoMin: J(F(res, "iCustoMin")) };
}

function entradas(d) {
    var cfg = {}, cf = d.config.getClass().getDeclaredFields();
    for (var i = 0; i < cf.length; i++) {
        if (java.lang.reflect.Modifier.isStatic(cf[i].getModifiers())) continue;
        cf[i].setAccessible(true); cfg[cf[i].getName()] = J(cf[i].get(d.config));
    }
    var s = d.secao;
    return {
        config: cfg,
        secao: { tipoSecao: s.getTipoSecao(), vinculacao: s.getTipoVinculacao(), hx: s.getHx(), hy: s.getHy(),
                 xm: s.getXm(), ym: s.getYm(), ix: s.getIX(), iy: s.getIY(), l: s.getL(), areaAc: s.getAreaAc(),
                 lambdaX: s.getLambdaX(), lambdaY: s.getLambdaY(), lambdaMax: s.getLambdaMax() },
        barras: J(d.armacao.getAs()),
        esforcos: J(d.esforcos.getListaEsforcos())
    };
}

function rodar(c) {
    var d;
    if (c.arquivo) {
        var ois = new java.io.ObjectInputStream(new java.io.FileInputStream(c.arquivo));
        d = ois.readObject(); ois.close();
    } else d = new Dados();
    if (c.config) for (var k in c.config) setF(d.config, k, c.config[k]);
    if (c.secao) secaoRetangular(d, c.secao);
    if (c.armacao) armacaoTela(d, c.armacao);
    if (c.barras) barras(d, c.barras);
    if (c.esforcos) esforcos(d, c.esforcos);
    var modo = c.modo || "verificar";
    var ent = entradas(d), t0 = java.lang.System.nanoTime(), out;
    if (modo === "dimensionar") {
        new (Java.type("pcalc.Dimensiona"))(d);
        out = saidaDimensionar(d);
    } else {
        verificar(d);
        out = saidaVerificar(d);
    }
    return { id: c.id, modo: modo, entradas: ent, saida: out,
             ms: (java.lang.System.nanoTime() - t0) / 1e6 };
}

var casos = JSON.parse(new JString(Files.readAllBytes(Paths.get(arguments[0])), "UTF-8"));
var saida = [];
for (var i = 0; i < casos.length; i++) {
    var r = rodar(casos[i]);
    saida.push(r);
    java.lang.System.err.println(r.id + " (" + r.modo + ") " + Math.round(r.ms) + " ms" +
        (r.modo === "verificar" ? "  FS mín " + r.saida.fsMin : ""));
}
var txt = JSON.stringify(saida, function (k, v) { return num(v); });
Files.write(Paths.get(arguments[1]), new JString(txt).getBytes("UTF-8"));
