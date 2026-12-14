const vscode = require('vscode');
const fs = require('node:fs/promises');
const path = require('node:path');
const crypto = require('node:crypto');
let pairing;
function timeout(promise,ms){let timer;return Promise.race([promise,new Promise(resolve=>{timer=setTimeout(()=>resolve([]),ms);})]).finally(()=>clearTimeout(timer));}
function safe(relative) {return typeof relative==='string' && !path.isAbsolute(relative) && !relative.split(/[\\/]/).some(p=>p==='..'||p.startsWith('.')||/secret|credential|password|token|private.?key/i.test(p)||['node_modules','bin','obj','dist','build','target','vendor','packages','third_party','artifacts'].includes(p.toLowerCase()));}
function valid(term) {return /^[A-Za-z_][A-Za-z0-9_.-]{1,99}$/.test(term)&&!/secret|password|credential|privatekey|api_key|apikey|access_token/i.test(term);}
function active() {return vscode.workspace.isTrusted && pairing && vscode.workspace.workspaceFolders?.some(f=>f.uri.scheme==='file'&&path.resolve(f.uri.fsPath).toLowerCase()===path.resolve(pairing.root).toLowerCase());}
exports.activate = context => {
    const status=vscode.window.createStatusBarItem(vscode.StatusBarAlignment.Right,100);
    function update(){status.text=active()?'Klang: snapshot paired':'Klang: disconnected';status.tooltip='Explicit local vocabulary snapshots; no background indexing or live server.';status.command='klang.refresh';status.show();}
    context.subscriptions.push(status,vscode.workspace.onDidChangeWorkspaceFolders(()=>{if(!active())pairing=undefined;update();}));
    context.subscriptions.push(vscode.commands.registerCommand('klang.connect',async()=>{
        if(!vscode.workspace.isTrusted)throw Error('Trust the intended workspace first.');
        const files=await vscode.window.showOpenDialog({canSelectMany:false,filters:{'Klang pairing':['json']}});if(!files)return;
        if((await fs.stat(files[0].fsPath)).size>1000000)throw Error('Pairing file too large.');
        const candidate=JSON.parse(await fs.readFile(files[0].fsPath,'utf8'));
        if(typeof candidate.root!=='string'||!/^[A-Fa-f0-9]{64}$/.test(candidate.key)||!Array.isArray(candidate.files)||candidate.files.length>2000||!candidate.files.every(safe))throw Error('Invalid pairing.');
        pairing=candidate;if(!active()){pairing=undefined;throw Error('Open the exact approved workspace first.');}update();vscode.window.showInformationMessage('Klang snapshot paired. Export is explicit; no source text is shared.');
    }));
    context.subscriptions.push(vscode.commands.registerCommand('klang.disconnect',()=>{pairing=undefined;update();}));
    context.subscriptions.push(vscode.commands.registerCommand('klang.refresh',async()=>{
        if(!active())throw Error('Connect the approved active workspace first.');
        const approved=pairing;const sources=[];let aborted=false;const deadline=Date.now()+30000;
        await vscode.window.withProgress({location:vscode.ProgressLocation.Notification,title:'Klang: collecting approved symbols',cancellable:true},async(_,cancel)=>{
            for(const file of approved.files.slice(0,200)) {
                if(cancel.isCancellationRequested||Date.now()>deadline||pairing!==approved){aborted=true;break;}if(!/\.(?:js|jsx|ts|tsx|cs|py|cpp|h|java|rs|go)$/i.test(file))continue;if(!safe(file))continue;
                const full=path.join(approved.root,file);let current=approved.root;let linked=false;
                for(const part of file.split(/[\\/]/)){current=path.join(current,part);try{if((await fs.lstat(current)).isSymbolicLink())linked=true;}catch{linked=true;}}
                if(linked)continue;let stat;try{stat=await fs.stat(full);}catch{continue;}if(stat.size>65536)continue;
                const symbols=await timeout(vscode.commands.executeCommand('vscode.executeDocumentSymbolProvider',vscode.Uri.file(full)),1500);
                const names=[];function visit(items,depth=0){if(depth>8)return;for(const symbol of (items||[]).slice(0,100)){const name=String(symbol.name||'').split('(')[0].trim();if(valid(name)&&names.length<100)names.push({text:name,kind:'Symbol'});if(symbol.children)visit(symbol.children,depth+1);}}visit(symbols);sources.push({file,terms:names});
            }
        });
        if(aborted)return;
        if(pairing!==approved||!active())throw Error('Workspace disconnected during export.');
        const destination=await vscode.window.showSaveDialog({defaultUri:vscode.Uri.file(path.join(approved.root,'workspace.klang-vocabulary.json')),filters:{'Klang vocabulary snapshot':['klang-vocabulary.json']}});if(!destination)return;
        const payload=JSON.stringify({root:approved.root,created:Math.floor(Date.now()/1000),sources});const mac=crypto.createHmac('sha256',Buffer.from(approved.key,'hex')).update(payload,'utf8').digest('hex');
        await fs.writeFile(destination.fsPath,JSON.stringify({payload,mac}),'utf8');vscode.window.showInformationMessage('Signed vocabulary snapshot exported. Import it explicitly in Klang.');
    }));update();
};
exports.deactivate = ()=>{pairing=undefined;};
exports._test={safe,valid};
