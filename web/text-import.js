"use strict";
let textImport={workspace:'',encoding:'auto',delimiter:'auto',clearEmpty:false,report:null,notice:''};
function textImportOptions(){
 if(textImport.workspace!==state.project.workspace)textImport={workspace:state.project.workspace,encoding:'auto',delimiter:'auto',clearEmpty:false,report:null,notice:''};
 const i=textImport,t=phrase;
 const select=(id,label,choices,value)=>selectOptions(id,label,choices.map(([key,zh,en])=>[key,t(zh,en)]),value);
 let body='<p class="field-hint">'+t('按原文匹配整个工程，将文件的翻译列导入译文列，不受当前筛选或页码限制。默认跳过空译文；未匹配和过期条目跳过，修改前自动备份。','Match source text across the entire project, regardless of filters or page. Empty translations, unmatched sources and obsolete entries are skipped by default. Changes are backed up.')+'</p>';
 body+='<div class="filter-fields">'+select('import-encoding',t('文件编码','File encoding'),[['auto','自动识别','Automatic'],['utf-8','UTF-8','UTF-8'],['utf-16le','UTF-16 LE','UTF-16 LE'],['utf-16be','UTF-16 BE','UTF-16 BE'],['gb18030','GB18030 / GBK（中文 ANSI）','GB18030 / GBK (Chinese ANSI)'],['windows-1252','Windows-1252（西文 ANSI）','Windows-1252 (Western ANSI)']],i.encoding)+select('import-delimiter',t('CSV 分隔符','CSV delimiter'),[['auto','自动识别','Automatic'],['comma','逗号','Comma'],['semicolon','分号','Semicolon'],['tab','制表符','Tab']],i.delimiter)+'</div>';
 body+='<label class="export-scope"><input id="import-clear-empty" type="checkbox" '+(i.clearEmpty?'checked':'')+'>'+t('空译文清空已有译文（默认关闭）','Clear existing translations for empty cells (off by default)')+'</label><p class="field-hint">'+t('建议表格软件保存为 CSV UTF-8。自动识别优先 UTF-8，中文 ANSI 尝试 GB18030；其他编码请手动选择。原文列按文本格式保留。','Save as CSV UTF-8 in your spreadsheet editor. Automatic detection prefers UTF-8, then tries GB18030 for Chinese ANSI. Choose other encodings explicitly and preserve the source column as text.')+'</p>';
 let status='';if(i.report){const r=i.report;const separator=({comma:t('逗号','Comma'),semicolon:t('分号','Semicolon'),tab:t('制表符','Tab')})[r.delimiter]||r.delimiter;
  status='<div id="text-import-result" role="status"><p>'+t('已导入全部文本。更新 / 未变化 / 空译文跳过 / 未匹配 / 过期：','Full import finished. Updated / unchanged / empty skipped / unmatched / obsolete: ')+[r.updated,r.unchanged,r.emptySkipped,r.unmatched,r.obsoleteSkipped].join(' / ')+'</p><p>'+t('读取编码：','Read encoding: ')+esc(r.encoding)+(separator?' · '+esc(separator):'')+'</p>'+(r.withIssues?'<p class="warning-list">'+t('已导入但有格式提示的词条：','Imported entries with format warnings: ')+r.withIssues+' · '+t('使用“占位符待检查”筛选查看。','Use the Placeholder issues filter to inspect them.')+'</p>':'')+'</div>';
 }
 if(i.notice)status+='<p id="text-import-notice" role="status">'+esc(I18n.text(i.notice))+'</p>';
 if(state.project.lastTextOperation)status+='<div class="button-row">'+btn(t('撤销最近文本导入／迁移','Undo last text import / transfer'),'import-undo')+'</div>';
 return disclosure(t('整表导入选项','Full import options'),body,'text-import-options')+status;
}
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
