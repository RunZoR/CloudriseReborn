// The game folder: CLOUDRISE_CLIENT, otherwise the one the server found and remembered in data/client-path.txt
const fs=require('fs'),path=require('path');const f=path.join(__dirname,'../../data/client-path.txt');
module.exports=process.env.CLOUDRISE_CLIENT||(fs.existsSync(f)?fs.readFileSync(f,'utf8').trim():null);
if(!module.exports){console.error('Spielordner unbekannt: einmal den Server starten oder CLOUDRISE_CLIENT setzen');process.exit(2)}
