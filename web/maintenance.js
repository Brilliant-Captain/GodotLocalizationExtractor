'use strict';
let migration={workspace:'',path:'',mode:'fill',match:'original',validate:true,preview:null,notice:''};
function maintenancePanel(){
 if(migration.workspace!==state.project.workspace)migration={workspace:state.project.workspace,path:'',mode:'fill',match:'original',validate:true,preview:null,notice:''};
 const m=migration,r=m.preview;
 const options=(id,label,rows,value)=>selectOptions(id,label,rows.map(x=>[x[0],phrase(x[1],x[2])]),value);
 let body='<p class="field-hint">'+phrase('先提取新版文本或导入新词表，再选择旧译文。所有规则都校验原文；空译文及过期条目跳过。','Extract the new version or import the new dictionary, then select the old translations. Every rule checks the source text; empty translations and obsolete entries are skipped.')+'</p>';
 body+='<div class="button-row">'+btn(phrase('选择旧词表','Choose old dictionary'),'maint-browse','','import')+'<span class="image-path" data-user-content>'+esc(m.path)+'</span></div><div class="filter-fields">';
 body+=options('maint-mode',phrase('处理方式','Operation'),[['fill','仅补空译文','Fill empty translations'],['overwrite','校验后覆盖译文','Overwrite verified translations'],['append','追加独有条目','Append unique entries']],m.mode);
 body+=options('maint-match',phrase('匹配规则','Match by'),[['original','原文一致','Exact source'],['key-original','Key + 原文','Key + source'],['context-original','Context + 原文','Context + source'],['exact','Key + Context + 原文','Key + context + source']],m.match)+'</div>';
 body+='<label class="export-scope"><input id="maint-validate" type="checkbox" '+(m.validate?'checked':'')+'>'+phrase('校验占位符、标签、空格及换行；有问题的条目跳过','Check placeholders, tags, spaces and line breaks; skip problematic entries')+'</label>';
 body+='<div class="button-row">'+btn(phrase('预览迁移','Preview transfer'),'maint-preview')+(r?btn(phrase('应用本次预览','Apply preview'),'maint-apply','primary'):'')+(state.project.lastTextOperation?btn(phrase('撤销最近迁移','Undo last transfer'),'maint-undo')+btn(phrase('导出本次差异 CSV','Export changed CSV'),'maint-export'):'')+'</div>';
 if(r){
  body+='<p role="status">'+phrase('更新 / 追加 / 冲突 / 跳过：','Updated / added / conflicts / skipped: ')+[r.updated,r.added,r.conflicts,r.skipped].join(' / ')+'</p><p class="field-hint">'+phrase('应用前保存备份；最多预览 200 行，完整报告保存在工程 text-history。','A backup is saved before applying. Preview shows up to 200 rows; the full report is kept in text-history.')+'</p><div class="transfer-preview"><table><thead><tr>'+[phrase('原文','Source'),phrase('当前译文','Current'),phrase('旧译文','Incoming'),phrase('状态','Status')].map(s=>'<th>'+s+'</th>').join('')+'</tr></thead><tbody>';
  body+=r.rows.map(row=>'<tr><td data-user-content>'+esc(row.original)+'</td><td data-user-content>'+esc(row.before)+'</td><td data-user-content>'+esc(row.after)+'</td><td>'+esc(transferDetail(row.status))+(row.detail?'<br>'+esc(transferDetail(row.detail)):'')+'</td></tr>').join('')+'</tbody></table></div>';
 }
 if(m.notice)body+='<p role="status">'+esc(m.notice)+'</p>';
 return disclosure(phrase('旧译文迁移与追加','Reuse and append old translations'),body,'text-transfer');
}
function transferDetail(value){
 const values={'updated':'Updated','added':'Added','conflict':'Conflict','skipped':'Skipped','旧词条已过期':'Incoming entry is obsolete','当前词条已过期':'Current entry is obsolete','原文已经存在':'Source already exists','Key 或上下文不匹配':'Key or context differs','同一原文有多种旧译文':'Conflicting translations for one source','空译文保持现状':'Empty translation skipped','相同 Key 的原文已变化':'Source text changed for the same key','新词表没有此原文':'Source is absent from the new dictionary','已有译文保持现状':'Existing translation retained','占位符或富文本标签不一致':'Placeholders or tags differ','首尾空格与原文不同':'Edge spaces differ','换行数量与原文不同':'Line break count differs'};
 const zh={updated:'更新',added:'追加',conflict:'冲突',skipped:'跳过'};
 return I18n.language==='en'?value.split('；').map(s=>values[s]||s).join('; '):zh[value]||value;
}
async function maintenanceAction(a){
 await saveTerm();
 if(a==='maint-browse'){const path=await rpc('browse',{kind:'json'});if(path){migration.path=path;migration.preview=null;migration.notice='';}return;}
 if(a==='maint-preview'){
  if(!migration.path)throw Error(phrase('请先选择旧词表。','Choose an old dictionary first.'));
  migration.preview=await rpc('text-preview',{path:migration.path,mode:migration.mode,match:migration.match,validate:migration.validate});migration.notice='';return;
 }
 if(a==='maint-apply'){
  if(!migration.preview)throw Error(phrase('请重新预览。','Preview the transfer again.'));
  const result=await rpc('text-apply',{token:migration.preview.token});state.project=result.project;migration.preview=null;
  migration.notice=phrase('迁移完成，备份及报告已保存。','Transfer completed; backup and report saved.');
 }else if(a==='maint-undo'){
  state.project=await rpc('text-undo');migration.preview=null;migration.notice=phrase('已恢复迁移前词表。','Restored the dictionary before the transfer.');
 }else if(a==='maint-export'){
  const path=await rpc('browse',{kind:'save-csv'});if(path){await rpc('text-export-changes',{path});migration.notice=phrase('本次实际修改的词条已导出。','Entries changed by the last transfer were exported.');}return;
 }
 state.selected=null;state.lastBuild=null;state.validation=null;state.fontResult=null;resetQueryCache();
}
function extractionRulesPanel(){
 if(!state.project)return '';
 const r=state.project.extractionRules||{};
 const area=(id,label,value)=>'<label>'+label+'<textarea id="'+id+'" rows="2" spellcheck="false">'+esc(value||'')+'</textarea></label>';
 return disclosure(phrase('提取规则','Extraction rules'),'<div class="form-body">'+selectOptions('rule-preset',phrase('候选范围','Candidate scope'),[['balanced',phrase('平衡（默认）','Balanced (default)')],['ui',phrase('明确 UI 与本地化表','UI and localization tables')],['broad',phrase('广泛候选（含标识符）','Broad candidates (including identifiers)')]],r.preset||'balanced')+localePicker('ruleSourceLocale',phrase('CSV 源语言','CSV source language'),state.project.sourceLocale||'auto',true)+area('rule-paths',phrase('排除路径：每行一个，支持 * 和 ?','Excluded paths: one per line; * and ? supported'),r.excludePaths)+area('rule-include',phrase('仅包含匹配原文（正则，留空不限）','Include source regex (empty means all)'),r.includePattern)+area('rule-exclude',phrase('排除匹配原文（正则）','Exclude source regex'),r.excludePattern)+'<p class="field-hint">'+phrase('规则保存到工程，下次提取生效。被规则排除的旧条目标记为过期，译文保留。','Rules are saved in the project and used on the next extraction. Excluded old entries become obsolete and retain their translations.')+'</p>'+btn(phrase('保存提取规则','Save extraction rules'),'rules-save','','save')+'</div>','extraction-rules');
}
async function saveExtractionRules(){
 const locale=input('ruleSourceLocale');
 if(!/^(auto|[a-z]{2,3}(?:_[A-Z][a-z]{3})?(?:_(?:[A-Z]{2}|[0-9]{3}))?)$/.test(locale))throw Error(phrase('源语言代码无效。','Invalid source locale.'));
 state.project=await rpc('extraction-rules',{preset:input('rule-preset'),excludePaths:input('rule-paths'),includePattern:input('rule-include'),excludePattern:input('rule-exclude')});
 state.project=await rpc('configure',{sourceLocale:locale});
}
function protectionPanel(){
 const p=state.project;
 return '<div class="field protection-field">'+selectOptions('modProtection',phrase('资源保护','Resource protection'),[['none',phrase('标准 PCK（默认）','Standard PCK (default)')],...(p.engineMajor===4?[['loader-aes',phrase('AES-256 加密封装','AES-256 wrapped package')]]:[])],p.modProtection||'none')+'<p class="field-hint">'+phrase('加密封装提高普通直接解包门槛。加载器携带密钥，游戏启动时临时解密，正常退出清理缓存；运行时提取仍然可能。','Wrapping deters ordinary unpacking. The loader carries the key, decrypts to a temporary cache at startup and cleans up on normal exit. Runtime extraction remains possible.')+'</p></div>';
}
function bindMaintenance(){
 for(const key of ['mode','match','validate']){
  const el=document.getElementById('maint-'+key);
  if(el)el.onchange=()=>{migration[key]=el.type==='checkbox'?el.checked:el.value;migration.preview=null;const apply=document.querySelector('[data-action=maint-apply]');if(apply)apply.remove();};
 }
}
