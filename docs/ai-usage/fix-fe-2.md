# fix-fe-2

- Herramienta: Kiro Crew, pp-frontend-engineer (modelo: Auto).
- Seed (resumen): la CSP de nginx (script-src 'self') bloquea el onload que Angular pone en el link de styles; añadir inlineCritical:false en produccion sin unsafe-inline.
- Resultado: frontend/angular.json, produccion: optimization {scripts:true, styles:{minify:true, inlineCritical:false}, fonts:true}.
- Verificacion: ng build OK; dist index.html: link rel=stylesheet sin onload ni media=print (0 'onload'); ng test --watch=false: 16 archivos, 58 de 58 OK. Docker no ejecutado (lo verifica QA).