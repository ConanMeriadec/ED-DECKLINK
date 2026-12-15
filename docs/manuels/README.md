# Manuels ED-DECKLINK (source HTML)

- `Manuel_FR.html` et `Manual_EN.html` sont la source des manuels ; la mise en page commune est dans `style.css`, les images dans `img/`.
- Modifiez le texte directement dans le HTML (un `<h1>` commence une nouvelle page ; la classe `pb` force un saut de page).
- Si le nombre de pages change, mettez à jour le total du pied de page (`/ 21` ou `/ 19`, dans le `<style>` en tête du HTML, = pages du PDF − 2) et les numéros du sommaire.
- Régénérez les PDF : `powershell -ExecutionPolicy Bypass -File build-manuels.ps1` (Google Chrome, sinon Microsoft Edge, en mode headless).
- Les PDF sont écrits dans `out/` (ignoré par git) ; le script signale un écart entre le total annoncé et le nombre réel de pages.
- Police : Fira Sans si elle est installée, sinon Segoe UI.
