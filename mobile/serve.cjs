const http=require('node:http'),fs=require('node:fs'),os=require('node:os')
const data=fs.readFileSync(__dirname+'/PanNote.html')
const addresses=Object.values(os.networkInterfaces()).flat().filter(n=>n.family==='IPv4'&&!n.internal&&/^(192\.168\.|10\.|172\.(1[6-9]|2\d|3[01])\.)/.test(n.address))
if(!addresses.length){console.error('请连接可信的家庭 Wi-Fi。');process.exit(1)}
for(let iface of addresses){
 const server=http.createServer((req,res)=>{
  if(req.url!=='/'||req.method!=='GET'){res.writeHead(404);res.end();return}
  res.writeHead(200,{'Content-Type':'text/html; charset=utf-8','X-Content-Type-Options':'nosniff'})
  res.end(data)
 })
 server.on('error',e=>console.error(e.message))
 server.listen(8174,iface.address,()=>console.log('在同一 Wi-Fi 的手机浏览器打开 http://'+iface.address+':8174/   按 Ctrl+C 关闭'))
}
