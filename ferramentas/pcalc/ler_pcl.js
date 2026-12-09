// Lê um projeto P-Calc (objeto pcalc.Dados serializado) e imprime os campos (só leitura)
var arq = arguments[0];
var ois = new java.io.ObjectInputStream(new java.io.FileInputStream(arq));
var d = ois.readObject(); ois.close();
function dump(o, nome, nivel) {
  if (o === null) { print(nome + " = null"); return; }
  var c = o.getClass();
  var fs = c.getDeclaredFields();
  print("== " + nome + " (" + c.getName() + ")");
  for (var i = 0; i < fs.length; i++) {
    var f = fs[i]; f.setAccessible(true);
    if (java.lang.reflect.Modifier.isStatic(f.getModifiers())) continue;
    var v = f.get(o);
    var s;
    if (v === null) s = "null";
    else if (v.getClass().isArray()) s = java.util.Arrays.deepToString(java.util.Arrays.asList(v).toArray()).substring(0, 400);
    else s = String(v); if (s.length > 400) s = s.substring(0, 400) + "…";
    print("  " + f.getName() + " = " + s);
  }
}
dump(d, "Dados", 0);
var fs = d.getClass().getDeclaredFields();
for (var i = 0; i < fs.length; i++) { var f = fs[i]; f.setAccessible(true); var v = f.get(d);
  if (v !== null && String(v.getClass().getName()).indexOf("pcalc.") == 0) dump(v, f.getName(), 1); }
