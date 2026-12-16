"use strict";
let textImport={workspace:'',encoding:'auto',delimiter:'auto',clearEmpty:false,report:null,notice:''};
function textImportOptions(){
 if(textImport.workspace!==state.project.workspace)textImport={workspace:state.project.workspace,encoding:'auto',delimiter:'auto',clearEmpty:false,report:null,notice:''};
 const i=textImport,t=phrase;
 const select=(id,label,choices,value)=>selectOptions(id,label,choices.map(([key,zh,en])=>[key,t(zh,en)]),value);
 let body='<p class="field-hint">'+t('按原文匹配整个工程，将文件的翻译列导入译文列，不受当前筛选或页码限制。默认跳过空译文；未匹配和过期条目跳过，修改前自动备份。','Match source text across the entire project, regardless of filters or page. Empty translations, unmatched sources and obsolete entries are skipped by default. Changes are backed up.')+'</p>';
 body+='<div class="filter-fields">'+select('import-encoding',t('文件编码','File encoding'),[['auto','自动识别','Automatic'],['utf-8','UTF-8','UTF-8'],['utf-16le','UTF-16 LE','UTF-16 LE'],['utf-16be','UTF-16 BE','UTF-16 BE'],['gb18030','GB18030 / GBK（中文 ANSI）','GB18030 / GBK (Chinese ANSI)'],['windows-1252','Windows-1252（西文 ANSI）','Windows-1252 (Western ANSI)']],i.encoding)+select('import-delimiter',t('CSV 分隔符','CSV delimiter'),[['auto','自动识别','Automatic'],['comma','逗号','Comma'],['semicolon','分号','Semicolon'],['tab','制表符','Tab']],i.delimiter)+'</div>';
 body+='<label class="export-scope"><input id="import-clear-empty" type="checkbox" '+(i.clearEmpty?'checked':'')+'>'+t('空译文清空已有译文（默认关闭）','Clear existing translations for empty cells (off by default)')+'</label><p class="field-hint">'+t('建议表格软件保存为 CSV UTF-8。自动识别优先 UTF-8，中文 ANSI 尝试 GB18030；其他编码请手动选择。原文列按文本格式保留。','Save as CSV UTF-8 in your spreadsheet editor. Automatic detection prefers UTF-8, then tries GB18030 for Chinese ANSI. Choose other encodings explicitly and preserve the source column as text.')+'</p>';
 return disclosure(t('导入设置','Import settings'),body,'text-import-options');
}
function textImportFeedback(){
 const i=textImport,r=i.report,t=phrase;
 if(!r&&!i.notice)return '';
 let heading=t('已恢复导入前的译文','Previous translations restored'),detail='',kind='neutral';
 if(r){
  if(r.updated>0){heading=t('已更新 '+r.updated+' 条译文',r.updated+' translations updated');kind=r.withIssues?'warning':'success';detail=r.withIssues?t('部分译文有格式提示，请在“占位符待检查”中查看。','Some translations have formatting warnings. Use the Placeholder issues filter.'):t('原文和来源信息已保留，可撤销本次修改。','Source text and metadata are preserved. You can undo this change.');}
  else if(r.emptySkipped>0&&r.emptySkipped===r.matched){heading=t('没有导入译文','No translations imported');kind='warning';detail=t('匹配到的 '+r.emptySkipped+' 条译文均为空，已保留工程原有内容。请填写 translation／翻译列后再导入。','All '+r.emptySkipped+' matching translation cells are empty. Existing text was preserved. Fill the translation column and import again.');}
  else if(r.matched===0){heading=t('没有匹配的词条','No matching entries');kind='warning';detail=t('请确认这是当前工程导出的词表，且原文列没有被修改。','Use a dictionary exported from this project and preserve its source column.');}
  else{heading=t('没有需要更新的译文','No translation changes');detail=t('匹配的译文与工程一致，或因空值、过期而跳过。','Matching translations are unchanged, empty or obsolete.');}
 }
 const button=(a,label)=>'<button type="button" data-action="'+a+'">'+label+'</button>';
 let html='<section id="text-import-result" class="import-feedback is-'+kind+'" aria-label="'+t('导入结果','Import result')+'"><div class="import-feedback-main"><span class="import-feedback-icon" aria-hidden="true">'+icon(kind==='success'?'check':'info')+'</span><div class="import-feedback-copy" role="status"><strong>'+esc(heading)+'</strong>'+(detail?'<p>'+esc(detail)+'</p>':'')+'</div><div class="import-feedback-actions">';
 if(r?.updated>0&&r.backup===state.project?.lastTextOperation?.backup)html+=button('import-undo',t('撤销','Undo'));
 html+='<button type="button" data-action="import-dismiss" class="import-feedback-dismiss" aria-label="'+t('关闭导入结果','Dismiss import result')+'">'+icon('close')+'</button></div></div>';
 if(r){
  const delimiter=({comma:t('逗号','Comma'),semicolon:t('分号','Semicolon'),tab:t('制表符','Tab')})[r.delimiter]||r.delimiter;
  const rows=[[t('更新','Updated'),r.updated],[t('未变化','Unchanged'),r.unchanged],[t('空译文跳过','Empty skipped'),r.emptySkipped],[t('未匹配','Unmatched'),r.unmatched],[t('过期','Obsolete'),r.obsoleteSkipped]];
  html+='<details id="text-import-details" class="import-feedback-details"><summary>'+t('查看导入详情','Import details')+'</summary><div class="import-feedback-statistics">'+rows.map(([label,value])=>'<div><span>'+esc(label)+'</span><strong>'+value+'</strong></div>').join('')+'</div><p class="import-feedback-format">'+t('文件格式：','File format: ')+esc((r.encoding||'').toUpperCase())+(delimiter?' · '+esc(delimiter):'')+'</p></details>';
 }
 return html+'</section>';
}
function dismissTextImport(){textImport.report=null;textImport.notice='';}

function bindTextImport(){
 for(const [id,key] of [['import-encoding','encoding'],['import-delimiter','delimiter'],['import-clear-empty','clearEmpty']]){
  const element=document.getElementById(id);if(element)element.onchange=()=>{textImport[key]=element.type==='checkbox'?element.checked:element.value;};
 }
}
async function importAllText(path){
 if(!state.project)throw Error(phrase('请先创建或打开工程。','Create or open a project first.'));
 if(textImport.workspace!==state.project.workspace)textImport={workspace:state.project.workspace,encoding:'auto',delimiter:'auto',clearEmpty:false,report:null,notice:''};
 await saveTerm();textImport.report=null;textImport.notice='';
 const result=await rpc('import-all',{path,encoding:textImport.encoding,delimiter:textImport.delimiter,clearEmpty:textImport.clearEmpty});
 state.project=result.project;textImport.workspace=result.project.workspace;textImport.report=result.report;
 state.selected=null;state.lastBuild=null;state.validation=null;state.fontResult=null;migration.preview=null;resetQueryCache();
}
async function undoTextImport(){
 await saveTerm();state.project=await rpc('text-undo');textImport.report=null;textImport.notice='已恢复导入前的译文。';state.selected=null;state.lastBuild=null;state.validation=null;state.fontResult=null;migration.preview=null;resetQueryCache();
}
