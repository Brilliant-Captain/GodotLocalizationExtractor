let marked:Element|null=null;
const files=(event:DragEvent)=>Array.from(event.dataTransfer?.types||[]).includes('Files');
const target=(event:DragEvent)=>{const el=event.target instanceof Element?event.target:null;return el?.closest<HTMLElement>('[data-path-drop]')||el?.closest('.ai-field')?.querySelector<HTMLElement>('[data-path-drop]')||document.querySelector<HTMLElement>('[data-default-path-drop]');};
const reset=()=>{marked?.classList.remove('ai-drop-active');marked=null;};
document.addEventListener('dragover',event=>{if(!files(event))return;event.preventDefault();reset();marked=target(event);marked?.classList.add('ai-drop-active');if(event.dataTransfer)event.dataTransfer.dropEffect=marked?'copy':'none';});
document.addEventListener('dragleave',event=>{if(!event.relatedTarget)reset();});
document.addEventListener('dragend',reset);
document.addEventListener('drop',event=>{
 if(!files(event))return;event.preventDefault();event.stopPropagation();const element=target(event),field=element?.dataset.pathDrop;
 const items=Array.from(event.dataTransfer?.items||[]).filter(item=>item.kind==='file');
 const native=event.dataTransfer?.files[0];const handle=(items[0] as DataTransferItem & {getAsFileSystemHandle?:()=>Promise<FileSystemHandle>})?.getAsFileSystemHandle?.().catch(()=>null);reset();
 const error=(text:string)=>window.dispatchEvent(new MessageEvent('message',{source:parent,origin:location.origin,data:{channel:'gloc-ai-response',message:{type:'aiError',text}}}));
 if(!field||element?.matches(':disabled')||element?.closest('fieldset:disabled'))return;
 if(items.length!==1){error('Drop one file or folder at a time.');return;}
 void (async()=>{try{const object=native||await handle;if(!object)throw Error('The dropped path is unavailable.');await (parent as any).rpc('drop',{target:field},[object]);}catch(e){error((e as Error).message);}})();
});
