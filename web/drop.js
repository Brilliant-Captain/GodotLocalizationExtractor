'use strict';
async function applyDrop(result){
 const path=result.path;
 if(result.target==='audio'){await audioAccept(path);return;}
 if(result.target==='audio-folder'){state.audioMatches=await rpc('match-audio',{path});return;}
 switch(result.target){
  case 'keyExe':state.form.keyExe=path;resetAesTools();break;
  case 'migration':migration.path=path;migration.preview=null;migration.notice='';break;
  case 'image':state.project=await rpc('replace-image',{id:state.imageSelected,path,layer:state.imageLayer||0});state.imagePreview=await rpc('preview-image',{id:state.imageSelected,layer:state.imageLayer||0});state.lastBuild=null;break;
  case 'image-output':state.imageExport=await rpc('export-image',{id:state.imageSelected,output:path,layer:state.imageLayer||0});break;
  case 'export':case 'export-csv':case 'changes':{
   const output=await rpc('browse',{kind:result.target==='export'?'save':'save-csv',directory:path});
   if(output){const query=state.exportFiltered?{query:queryOptions()}:{};await rpc(result.target==='changes'?'text-export-changes':'export',{path:output,...query});}break;
  }
  case 'source':
   state.form.resourceKey='';state.form.keyExe='';state.form.source=result.inspection.source;state.info=result.inspection;state.aesInfo=result.inspection;state.aesKey='';state.form.name=result.inspection.name;
   if(!state.form.workspace)state.form.workspace=result.suggestedWorkspace;
   state.requiresNewProject=!!state.project&&state.project.source.toLowerCase()!==result.inspection.source.toLowerCase();state.page='extract';break;
  case 'workspace':state.form.workspace=path;state.page='extract';break;
  case 'project':state.project=await rpc('open',{path});syncProjectInput();state.requiresNewProject=false;state.selected=null;state.fontResult=null;state.validation=null;state.lastBuild=null;state.page='home';break;
  case 'dictionary':await importAllText(path);state.page='texts';break;
  case 'font':case 'gameExe':case 'output':
   if(!state.project)throw Error('请先创建或打开工程。');state.project=await rpc('configure',{[result.target]:path});
   if(result.target==='font'){state.fontResult=null;state.page='font';}else state.page='build';break;
 }
}
(() => {
 let depth=0,marked=null;
 const containsFiles=e=>Array.from(e.dataTransfer?.types||[]).includes('Files');
 const destination=e=>{const el=e.target instanceof Element?e.target:null;return el?.closest('[data-drop-target]')||el?.closest('.field')?.querySelector('[data-drop-target]')||null;};
 function reset(){depth=0;marked?.classList.remove('path-drop-active');marked=null;document.getElementById('drop-overlay')?.classList.add('hidden');}
 function mark(e){const next=destination(e);if(next!==marked){marked?.classList.remove('path-drop-active');marked=next;marked?.classList.add('path-drop-active');}const overlay=document.getElementById('drop-overlay');if(overlay){overlay.classList.remove('hidden');overlay.textContent=I18n.text(state.busy?'请等待当前任务完成后再拖入文件。':marked?'松开鼠标，自动填写或打开文件':'松开鼠标，自动识别文件或文件夹');}}
 window.addEventListener('dragenter',e=>{if(containsFiles(e)){e.preventDefault();depth++;mark(e);}});
 window.addEventListener('dragover',e=>{if(containsFiles(e)){e.preventDefault();mark(e);e.dataTransfer.dropEffect=state.busy?'none':'copy';}});
 window.addEventListener('dragleave',e=>{if(containsFiles(e)&&--depth<=0)reset();});window.addEventListener('dragend',reset);window.addEventListener('blur',reset);
 window.addEventListener('drop',e=>{
  if(!containsFiles(e))return;e.preventDefault();e.stopPropagation();
  const target=destination(e)?.dataset.dropTarget||'auto';const files=Array.from(e.dataTransfer.files||[]);const items=Array.from(e.dataTransfer.items||[]).filter(i=>i.kind==='file');
  const handles=items.map(item=>item.getAsFileSystemHandle?item.getAsFileSystemHandle().catch(()=>null):Promise.resolve(null));reset();
  run(async()=>{
   if(state.busy)throw Error('请等待当前任务完成后再拖入文件。');if(state.about)throw Error('请关闭关于窗口后再拖入文件。');
   if(items.length!==1||files.length>1)throw Error('请每次拖入一个文件或文件夹。');capture();await saveTerm();
   const native=files[0]||(await Promise.all(handles))[0];if(!native)throw Error('拖入的路径无效。');
   await applyDrop(await rpc('drop',{target},[native]));
  });
 });
})();

function bindPathDrops(){
 const targets={'audio-import':'audio','audio-folder':'audio-folder',open:'project','source-folder':'source',import:'dictionary','import-all':'dictionary','maint-browse':'migration','image-import':selectedImage()?.isHdr?'image-hdr':'image','image-export':'image-output',export:'export','export-csv':'export-csv','maint-export':'changes'};
 for(const [action,target] of Object.entries(targets))document.querySelectorAll('[data-action="'+action+'"]').forEach(el=>el.dataset.dropTarget=target);
 document.querySelectorAll('[data-pick]').forEach(el=>el.dataset.dropTarget=el.dataset.pick);
}
