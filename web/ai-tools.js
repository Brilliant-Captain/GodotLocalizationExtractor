"use strict";
I18n.extend({"AI 翻译":"AI Translation"});
function ai(){return '<div id="ai-slot" style="height:100%;min-height:360px"></div>';}
let aiVisible=false,aiContext='',aiLanguage='',aiObserver;
function positionAiFrame(){
 const frame=document.getElementById('ai-frame'),slot=document.getElementById('ai-slot');
 if(!frame)return;
 const visible=!!slot&&state.page==='ai'&&!state.about;
 frame.style.display=visible?'block':'none';
 if(visible){const box=slot.getBoundingClientRect();Object.assign(frame.style,{left:box.left+'px',top:box.top+'px',width:box.width+'px',height:box.height+'px'});}
}
function syncAiFrame(){
 const slot=document.getElementById('ai-slot');let frame=document.getElementById('ai-frame');
 const context=state.project?.workspace||'',visible=!!slot;
 if(slot&&!frame){
  frame=document.createElement('iframe');frame.id='ai-frame';frame.title=phrase('AI 翻译','AI Translation');
  frame.src='ai/index.html?lang='+encodeURIComponent(I18n.language);frame.style.position='fixed';frame.style.zIndex='10';
  document.body.appendChild(frame);aiLanguage=I18n.language;
 }else if(frame&&visible){
  if(aiLanguage!==I18n.language){forwardAi({type:'language',language:I18n.language});aiLanguage=I18n.language;}
  if(!aiVisible||context!==aiContext)forwardAi({type:'aiRefresh'});
 }
 aiVisible=visible;aiContext=context;aiObserver?.disconnect();
 if(slot){aiObserver=new ResizeObserver(positionAiFrame);aiObserver.observe(slot);}
 positionAiFrame();
}
window.addEventListener('resize',positionAiFrame);
window.addEventListener('scroll',positionAiFrame,true);
function forwardAi(message){
 if(message.type==="aiApplied"){
  state.project=message.project;state.selected=null;state.lastBuild=null;state.validation=null;state.fontResult=null;resetQueryCache();
  state.page=message.page||"texts";render();return;
 }
 if(message.type==="aiBound"){state.project=message.project;return;}
 document.getElementById("ai-frame")?.contentWindow.postMessage({channel:"gloc-ai-response",message},location.origin);
}
window.addEventListener("message",event=>{
 const frame=document.getElementById("ai-frame");
 if(!frame||event.source!==frame.contentWindow||event.origin!==location.origin||event.data?.channel!=="gloc-ai-request")return;
 const message=event.data.message;
 if(message?.type==="ai")rpc("ai",{...message,...(message.op==="syncWorkbench"?{query:queryOptions()}:{})}).catch(error=>forwardAi({type:"aiError",text:error.message}));
 else if(message?.type==="setLanguage"){I18n.set(message.language);render();}
});
