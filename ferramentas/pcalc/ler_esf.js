var ois = new java.io.ObjectInputStream(new java.io.FileInputStream(arguments[0]));
var d = ois.readObject(); ois.close();
function F(o,n){var f=o.getClass().getDeclaredField(n); f.setAccessible(true); return f.get(o);}
function S(x){ if (x===null) return "null"; var c=x.getClass(); if(!c.isArray()) { if (x instanceof java.util.List){var s=[];for(var i=0;i<x.size();i++)s.push(S(x.get(i)));return "["+s.join(", ")+"]";} return String(x);} var n=java.lang.reflect.Array.getLength(x); var s=[]; for(var i=0;i<n;i++) s.push(S(java.lang.reflect.Array.get(x,i))); return "["+s.join(", ")+"]"; }
print("esforcos: "+S(F(F(d,"esforcos"),"esforcos")));
print("barras: "+S(F(F(d,"armacao"),"as")));
var r=F(d,"resultados");
print("res.esforcos: "+S(F(r,"esforcos")));
print("momentoMin: "+S(F(r,"momentoMin")));
print("eiSecX1: "+S(F(r,"eiSecX1")));
