exports.run=async()=>{
 const vscode=require('vscode');const fs=require('node:fs');const path=require('node:path');const assert=require('node:assert/strict');
 const extension=vscode.extensions.getExtension('silasnet.klang-workspace');assert(extension);await extension.activate();
 const commands=await vscode.commands.getCommands();for(const name of ['klang.connect','klang.refresh','klang.disconnect'])assert(commands.includes(name));
 const file=vscode.Uri.file(path.join(vscode.workspace.workspaceFolders[0].uri.fsPath,'sample.js'));await vscode.workspace.openTextDocument(file);let symbols=[];
 for(let i=0;i<10;i++){symbols=await vscode.commands.executeCommand('vscode.executeDocumentSymbolProvider',file)||[];if(symbols.length)break;await new Promise(resolve=>setTimeout(resolve,500));}
 assert(symbols.some(s=>s.name==='BuildReport'));fs.writeFileSync(process.env.KLANG_EXTENSION_REPORT,JSON.stringify({commandsRegistered:true,realJavascriptSymbolProvider:true,trusted:vscode.workspace.isTrusted,scope:'isolated installed VS Code extension host; interactive pairing/export remains manual'}));
};
