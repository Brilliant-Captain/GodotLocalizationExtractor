type Listener=(event:{data:any})=>void;
const listeners=new Set<Listener>();
export const bridge={
 postMessage(message:object){parent.postMessage({channel:"gloc-ai-request",message},location.origin)},
 addEventListener(_type:string,listener:Listener){listeners.add(listener)},
 removeEventListener(_type:string,listener:Listener){listeners.delete(listener)}
};
window.addEventListener("message",event=>{if(event.source===parent&&event.origin===location.origin&&event.data?.channel==="gloc-ai-response")for(const listener of listeners)listener({data:event.data.message})});
