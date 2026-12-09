# P-Calc 1.4 — ferramentas locais (fase 3, pilares — docs/21)

- `referencias/PCalc-1.4.exe` é um jar Java embrulhado. O código descompilado fica **só local** em `ferramentas/pcalc-local/`
  (no `.gitignore`). Para regenerar (Java 8 instalado):
  1. extrair o jar: `python -I -c "import zipfile,sys;s=zipfile.ZipFile(sys.argv[1]);d=zipfile.ZipFile(sys.argv[2],'w',8);[d.writestr(i,s.read(i.filename)) for i in s.infolist()];d.close()" referencias/PCalc-1.4.exe ferramentas/pcalc-local/pcalc.jar`
  2. baixar o CFR 0.152 (https://github.com/leibnitz27/cfr/releases) para `ferramentas/pcalc-local/`
  3. `java -jar cfr-0.152.jar pcalc.jar --outputdir fonte --jarfilter '^(pcalc|configDefault|dados)\..*'`
- Ler um projeto salvo do P-Calc (objeto Java serializado), com as próprias classes do programa (sem compilar nada):
  `jjs -cp ferramentas/pcalc-local/pcalc.jar ferramentas/pcalc/ler_pcl.js -- referencias/P1` (todos os campos) ou
  `ler_esf.js` (esforços, barras e resultados). `jjs` = `C:\Program Files\Java\jre1.8.0_481\bin\jjs.exe`.
- **Oráculo (PI2a):** `oraculo.js` roda o cálculo do P-Calc para uma lista de casos (formato no cabeçalho do script):
  `jjs -cp ferramentas/pcalc-local/pcalc.jar ferramentas/pcalc/oraculo.js -- casos.json saida.json`.
  O golden é gerado por `python tests/gerar_golden_pcalc.py` (variável `JJS` se o Java estiver em outro lugar).
