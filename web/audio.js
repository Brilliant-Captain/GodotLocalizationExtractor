'use strict';
const audioSize=50;
let audioWorkspace='';
const at=(zh,en)=>I18n.language==='en'?en:zh;
const audioCount=()=>state.project?.audio?.filter(i=>i.hasReplacement&&i.enabled).length||0;
function audioRows(){const s=(state.audioSearch||'').toLowerCase(),f=state.audioFilter||'all';return (state.project?.audio||[]).filter(i=>(i.displayPath+' '+i.resourcePath).toLowerCase().includes(s)).filter(i=>f==='all'||f==='ready'&&!i.issue||f==='replaced'&&i.hasReplacement||f==='enabled'&&i.hasReplacement&&i.enabled||f==='unsupported'&&i.issue);}
function selectedAudio(){return state.project?.audio?.find(i=>i.id===state.audioSelected);}
function audioButton(zh,en,action,disabled=false,style='',ic=''){return btn(at(zh,en),action,style,ic).replace('<button ','<button data-audio-unavailable="'+disabled+'" ');}
function audioSelect(id){state.audioSelected=id;state.audioOriginal=null;state.audioReplacement=null;state.audioAutoPlay='';}
function audioTable(){
 const rows=audioRows(),pages=Math.max(1,Math.ceil(rows.length/audioSize));state.audioPage=Math.min(state.audioPage||0,pages-1);
 return '<div class="audio-table-scroll"><table class="audio-table"><thead><tr><th>'+at('使用','Use')+'</th><th>'+at('名称与目录','Name and folder')+'</th><th>'+at('格式 / 时长','Format / length')+'</th></tr></thead><tbody>'+rows.slice(state.audioPage*audioSize,(state.audioPage+1)*audioSize).map(i=>
  '<tr data-audio-id="'+esc(i.id)+'" tabindex="0" aria-selected="'+(i.id===state.audioSelected)+'" class="'+(i.id===state.audioSelected?'selected':'')+'"><td><input type="checkbox" data-audio-enabled="'+esc(i.id)+'" aria-label="'+esc(at('加入补丁：','Include in patch: ')+i.displayPath)+'" '+(i.hasReplacement&&i.enabled?'checked ':'')+(!i.hasReplacement||state.busy?'disabled':'')+'></td><td><strong data-user-content>'+esc(i.displayPath.split('/').pop())+'</strong><small data-user-content title="'+esc(i.displayPath)+'">'+esc(i.displayPath)+'</small><span class="audio-badge '+(i.issue?'warning':'')+'">'+(i.issue?at('需适配','Needs adapter'):i.hasReplacement?i.enabled?at('已启用替换','Replacement enabled'):at('替换已停用','Replacement disabled'):at('原声','Original'))+'</span></td><td>'+esc(i.codec||i.format)+'<small>'+(i.seconds?i.seconds.toFixed(2)+' s':'—')+(i.loop?' · '+at('循环','Loop'):'')+'</small></td></tr>'
 ).join('')+'</tbody></table>'+(!rows.length?'<div class="audio-empty">'+at(state.project.audioScannedAt?'没有匹配的音频，请调整筛选。':'扫描后即可浏览原声，无需先准备替换文件。',state.project.audioScannedAt?'No matching audio. Adjust the filters.':'Scan to browse originals. Replacement files are not required.')+'</div>':'')+'</div><div class="audio-pagination">'+audioButton('上一页','Previous page','audio-page-prev',state.audioPage===0)+'<span>'+(state.audioPage+1)+' / '+pages+' · '+rows.length+'</span>'+audioButton('下一页','Next page','audio-page-next',state.audioPage+1>=pages)+'</div>';
}
function audioPlayer(side){
 const preview=side==='original'?state.audioOriginal:state.audioReplacement;
 return '<audio id="audio-player-'+side+'" controls preload="metadata" aria-label="'+(side==='original'?at('原声播放器','Original player'):at('替换播放器','Replacement player'))+'" '+(preview?'src="'+esc(preview.data)+'"':'')+'></audio>'+(preview?.clipped?'<small>'+at('长音频试听前 60 秒；导出与补丁保留完整长度。','Preview: first 60 seconds. Exports and patches keep the full length.')+'</small>':'');
}
function audioDetail(){
 const i=selectedAudio();if(!i)return '<div class="audio-empty">'+icon('audio')+'<p>'+at('选择一条音频，试听或指定替换。','Choose an audio resource to listen or assign a replacement.')+'</p></div>';
 const rows=audioRows(),index=rows.findIndex(r=>r.id===i.id),mp3=['mp3','mp3str'].includes(i.format);
 return '<div class="audio-detail-body"><div class="audio-detail-title"><h2 data-user-content>'+esc(i.displayPath.split('/').pop())+'</h2><span>'+esc(i.codec||i.format)+'</span></div><p class="audio-path" data-user-content>'+esc(i.displayPath)+'</p><div class="audio-facts"><span>'+i.seconds.toFixed(2)+' s</span>'+(i.sampleRate?'<span>'+i.sampleRate+' Hz</span>':'')+(i.channels?'<span>'+i.channels+' '+at('声道','ch')+'</span>':'')+'<span>'+(i.bytes/1048576).toFixed(2)+' MiB</span>'+(i.loop?'<span>'+at('保留循环设置','Loop settings preserved')+'</span>':'')+'</div>'+(i.issue?'<p class="error-banner">'+esc(I18n.text(i.issue))+'</p>':'')+
 '<section class="audio-listen"><div><h3>'+at('原声','Original')+'</h3>'+audioButton('试听原声','Play original','audio-play-original',!!i.issue,'','play')+'</div>'+audioPlayer('original')+'</section>'+
 '<section class="audio-listen"><div><h3>'+at('替换音频','Replacement')+'</h3>'+audioButton('试听替换','Play replacement','audio-play-replacement',!i.hasReplacement,'','play')+'</div>'+audioPlayer('replacement')+'<p class="audio-path" data-user-content>'+esc(i.replacementName||at('尚未指定替换','No replacement assigned'))+'</p>'+(i.hasReplacement?'<p class="audio-duration">'+at('替换时长','Replacement length')+': '+i.replacementSeconds.toFixed(2)+' s'+(Math.abs(i.replacementSeconds-i.seconds)>.2?' · '+at('时长不同，请留意对白与字幕同步。','Length differs; check dialogue and subtitle timing.'):'')+'</p>':'')+'</section>'+
 '<div class="audio-detail-actions">'+audioButton('指定替换','Assign replacement','audio-import',!!i.issue,'primary','import')+audioButton('清除替换','Clear replacement','audio-clear',!i.hasReplacement,'','close')+audioButton('导出原声 WAV','Export original WAV','audio-export',!!i.issue,'','export')+'</div><p class="field-hint">'+at(mp3?'此资源使用 MP3，请提供 MP3 替换。':'支持 WAV、OGG、MP3；自动转换为原音频资源类型。',mp3?'This resource uses MP3. Provide an MP3 replacement.':'Accepts WAV, OGG and MP3; converts to the original resource type.')+'</p>'+
 '<div class="audio-navigation">'+audioButton('上一条','Previous track','audio-prev',index<=0)+audioButton('下一条','Next track','audio-next',index<0||index+1>=rows.length)+'<label><input id="audio-continuous" type="checkbox" '+(state.audioContinuous?'checked':'')+'>'+at('连续原声试听','Play originals continuously')+'</label></div></div>';
}
function audioMatches(){
 const rows=state.audioMatches;if(!rows)return '';const ready=rows.filter(i=>!i.issue&&i.path);
 return '<section class="audio-match-panel" role="status"><div class="audio-match-heading"><strong>'+at('批量匹配','Batch matching')+': '+ready.length+' / '+rows.length+'</strong>'+audioButton('导入匹配项','Import matched files','audio-apply',!ready.length,'primary','import')+audioButton('关闭','Dismiss','audio-dismiss')+'</div><details><summary>'+at('查看匹配与冲突详情','View matches and conflicts')+'</summary><div class="audio-match-list">'+rows.map(i=>'<p><span data-user-content>'+esc(i.resource)+'</span><small>'+(i.issue?esc(I18n.text(i.issue)):'<span data-user-content>'+esc(i.path)+'</span>')+'</small></p>').join('')+'</div></details></section>';
}
function audio(){
 if(!state.project)return noProject();
 return '<div class="audio-workspace"><div class="workspace-toolbar audio-toolbar"><div class="toolbar-search"><input id="audio-search" aria-label="'+at('搜索音频名称或目录','Search audio names or folders')+'" placeholder="'+at('搜索音频名称或目录…','Search audio names or folders…')+'" value="'+esc(state.audioSearch||'')+'"><select id="audio-filter" aria-label="'+at('音频状态','Audio status')+'">'+[['all','全部音频','All audio'],['ready','可处理','Supported'],['replaced','已指定替换','Assigned'],['enabled','已启用替换','Enabled'],['unsupported','需适配','Needs adapter']].map(([v,zh,en])=>'<option value="'+v+'" '+(state.audioFilter===v?'selected':'')+'>'+at(zh,en)+'</option>').join('')+'</select></div><div class="toolbar-buttons">'+audioButton('扫描音频','Scan audio','audio-scan',false,'','scan')+audioButton('批量匹配目录','Match a folder','audio-folder',!state.project.audio?.length,'','folder')+audioButton('交给补丁发布','Send to packaging','audio-package',!audioCount(),'primary','package')+'</div></div>'+
 '<div class="audio-summary"><span>'+(state.project.audio?.length||0)+' '+at('条音频','audio resources')+' · '+audioCount()+' '+at('条替换已启用','enabled replacements')+'</span>'+audioButton('导出筛选原声 WAV','Export filtered originals','audio-export-filtered',!audioRows().some(i=>!i.issue),'','export')+'</div>'+audioMatches()+
 (state.audioExport?'<div class="audio-export-result" role="status"><span>'+at('已导出','Exported')+' '+state.audioExport.count+' '+at('条音频','audio files')+'</span>'+audioButton('打开导出目录','Open export folder','audio-open-export')+'</div>':'')+
 '<div class="audio-grid"><section class="pane audio-library" id="audio-library">'+audioTable()+'</section><section class="pane audio-detail" id="audio-detail">'+audioDetail()+'</section></div></div>';
}
function updateAudioBusy(){document.querySelectorAll('[data-audio-unavailable]').forEach(b=>b.disabled=state.busy||b.dataset.audioUnavailable==='true');document.querySelectorAll('[data-audio-enabled]').forEach(b=>b.disabled=state.busy||!state.project?.audio?.find(i=>i.id===b.dataset.audioEnabled)?.hasReplacement);}
function bindAudioRows(){
 document.querySelectorAll('[data-audio-id]').forEach(row=>{const select=()=>{if(!state.busy)run(async()=>audioSelect(row.dataset.audioId));};row.onclick=e=>{if(!e.target.closest('input'))select();};row.onkeydown=e=>{if(e.target===row&&(e.key==='Enter'||e.key===' ')){e.preventDefault();select();}};});
 document.querySelectorAll('[data-audio-enabled]').forEach(box=>box.onchange=()=>run(async()=>{state.project=await rpc('enable-audio',{id:box.dataset.audioEnabled,enabled:box.checked});state.lastBuild=null;state.validation=null;}));
 document.querySelectorAll('#audio-library [data-action]').forEach(b=>b.onclick=()=>action(b.dataset.action));
}
function bindAudio(){
 if(state.page!=='audio'||!state.project)return;
 if(audioWorkspace!==state.project.workspace){audioWorkspace=state.project.workspace;audioSelect(null);state.audioMatches=null;state.audioSearch='';state.audioFilter='all';state.audioPage=0;state.audioExport=null;queueMicrotask(render);return;}
 bindAudioRows();
 document.getElementById('audio-search').oninput=e=>{state.audioSearch=e.target.value;state.audioPage=0;document.getElementById('audio-library').innerHTML=audioTable();bindAudioRows();updateAudioBusy();};
 document.getElementById('audio-filter').onchange=e=>run(async()=>{state.audioFilter=e.target.value;state.audioPage=0;});
 document.getElementById('audio-continuous')?.addEventListener('change',e=>state.audioContinuous=e.target.checked);
 for(const side of ['original','replacement']){
  const player=document.getElementById('audio-player-'+side);if(!player)continue;
  player.onplay=()=>document.getElementById('audio-player-'+(side==='original'?'replacement':'original'))?.pause();
  player.onerror=()=>{if(player.getAttribute('src'))state.error=at('试听播放失败，请尝试导出原声。','Playback failed. Try exporting the original.');};
  if(side==='original')player.onended=()=>{if(state.audioContinuous&&!state.busy){const rows=audioRows(),index=rows.findIndex(i=>i.id===state.audioSelected);if(index>=0&&index+1<rows.length)action('audio-next');}};
  if(state.audioAutoPlay===side){state.audioAutoPlay='';player.play().catch(()=>{});}
 }
 updateAudioBusy();
}
async function audioAccept(path,id=state.audioSelected){state.project=await rpc('replace-audio',{id,path});audioSelect(id);state.lastBuild=null;state.validation=null;}
async function audioAction(a){switch(a){
 case'audio-scan':state.project=await rpc('scan-audio');audioSelect(null);state.audioMatches=null;state.audioPage=0;state.lastBuild=null;state.validation=null;break;
 case'audio-import':{const path=await rpc('browse',{kind:'audio'});if(path)await audioAccept(path);break;}
 case'audio-clear':state.project=await rpc('clear-audio',{id:state.audioSelected});state.audioReplacement=null;state.lastBuild=null;state.validation=null;break;
 case'audio-play-original':case'audio-play-replacement':{const side=a.endsWith('-original')?'original':'replacement',id=state.audioSelected,result=await rpc('preview-audio',{id,side});if(state.audioSelected===id){state[side==='original'?'audioOriginal':'audioReplacement']=result;state.audioAutoPlay=side;}break;}
 case'audio-prev':case'audio-next':{const rows=audioRows(),index=rows.findIndex(i=>i.id===state.audioSelected)+(a==='audio-prev'?-1:1);if(index>=0&&index<rows.length){audioSelect(rows[index].id);state.audioPage=Math.floor(index/audioSize);await audioAction('audio-play-original');}break;}
 case'audio-page-prev':state.audioPage=Math.max(0,(state.audioPage||0)-1);break;
 case'audio-page-next':state.audioPage=(state.audioPage||0)+1;break;
 case'audio-folder':{const path=await rpc('browse',{kind:'folder'});if(path)state.audioMatches=await rpc('match-audio',{path});break;}
 case'audio-apply':state.project=await rpc('import-audio',{items:state.audioMatches.filter(i=>!i.issue&&i.path).map(i=>({id:i.id,path:i.path}))});state.audioMatches=null;audioSelect(state.audioSelected);state.lastBuild=null;state.validation=null;break;
 case'audio-dismiss':state.audioMatches=null;break;
 case'audio-export':case'audio-export-filtered':{const output=await rpc('browse',{kind:'folder'});if(output)state.audioExport=await rpc('export-audio',{output,ids:a==='audio-export'?[state.audioSelected]:audioRows().filter(i=>!i.issue).map(i=>i.id)});break;}
 case'audio-open-export':await rpc('reveal',{path:state.audioExport.output});break;
 case'audio-package':state.page='build';break;
}}
I18n.extend({'音频汉化':'Audio localization','音频替换':'Audio replacement','替换音频':'Audio replacements','浏览、试听、替换并发布本地化音频。':'Browse, listen, replace and package localized audio.'});

I18n.extend({"请先选择音频资源。": "Select an audio resource first.", "音频记录无效，请重新扫描。": "Audio record is invalid. Scan again.", "原音频已变化，请重新扫描。": "Source audio changed. Scan again.", "原音频不存在，请重新扫描。": "Source audio is missing. Scan again.", "音频转换组件启动失败。": "Audio converter did not start.", "音频转换超时。": "Audio conversion timed out.", "音频转换失败。": "Audio conversion failed.", "单次最多扫描 10,000 条音频。": "Scan at most 10,000 audio resources.", "音频替换支持 Godot 4。": "Audio replacement requires Godot 4.", "音频超过 128 MiB。": "Audio exceeds 128 MiB.", "差分音频需要单独适配。": "Differential audio requires an adapter.", "暂存音频已变化，请重新导入替换。": "Staged audio changed. Import the replacement again.", "音频预览文件无效。": "Audio preview is invalid.", "请选择替换音频目录。": "Choose the replacement audio folder.", "单次最多匹配 10,000 个音频文件。": "Match at most 10,000 audio files.", "原资源存在重名，请保留相对目录。": "Duplicate source filename. Keep the relative folders.", "没有匹配文件。": "No matching file.", "存在多个匹配文件。": "Multiple replacement files match.", "请选择 1–5000 条不重复的音频资源。": "Choose 1–5000 distinct audio resources.", "请选择不超过 128 MiB 的 WAV、OGG 或 MP3。": "Choose WAV, OGG or MP3 audio up to 128 MiB.", "MP3 资源需要 MP3 替换文件。": "MP3 resources require an MP3 replacement.", "音频导出目录请放在原始资源目录之外。": "Export audio outside the source directory.", "导出路径重名，请分别导出这些资源。": "Export paths overlap. Export these resources separately.", "音频路径与补丁资源冲突。": "Audio path conflicts with patch resources.", "音频流格式尚未支持。": "Unsupported audio stream.", "音频时长无效。": "Invalid audio duration.", "音频超过 10 分钟。": "Audio exceeds 10 minutes.", "音频解码失败。": "Audio decoding failed.", "请选择时长不超过 10 分钟的有效音频。": "Choose valid audio up to 10 minutes.", "替换音频编码与原资源不匹配。": "Replacement codec does not match the original stream.", "音频资源保存失败。": "Audio resource save failed.", "音频资源回读失败。": "Audio resource readback failed.", "请至少填写一条译文，或启用图片、音频替换。": "Enter at least one translation, or enable image/audio replacements."});
