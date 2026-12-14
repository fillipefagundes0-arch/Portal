// Browser checks executed through cua_repl only. No browser transport of its own.
export function registrationChecks(tab){
 const results=[];
 const check=(condition,name)=>{if(!condition)throw new Error(name);results.push({name,passed:true});};
 async function state(){return await tab.getAXState({emit:false,disableDiffing:true});}
 async function field(label,value){const ax=await state();const line=ax.split('\n').find(l=>l.includes('text field (settable)')&&(l.includes('Description: '+label+',')||l.trim().endsWith('Description: '+label)||l.trim().endsWith(') '+label)));if(!line)throw new Error('Missing field '+label);await tab.setValue(Number(line.trim().match(/^\d+/)[0]),value);await tab.pressKey(null,'Tab');return await state();}
 async function button(name){const ax=await state();const line=ax.split('\n').find(l=>l.trim().match(new RegExp('^\\d+ button '+name.replace(/[.*+?^${}()|[\]\\]/g,'\\$&')+'$')));if(!line)throw new Error('Missing button '+name);await tab.click(Number(line.trim().match(/^\d+/)[0]));return await state();}
 async function tabTo(name){await tab.playwright.getByRole('tab',{name,exact:true}).click();return await state();}
 async function combo(label,option){let ax=await state();let line=ax.split('\n').find(l=>l.includes('combo box (collapsed) Description: '+label+','));if(!line)throw new Error('Missing combo '+label);await tab.click(Number(line.trim().match(/^\d+/)[0]));ax=await state();line=ax.split('\n').find(l=>l.includes('Value: '+option+', ID:'));if(!line)throw new Error('Missing option '+option+'\n'+ax);await tab.click(Number(line.trim().match(/^\d+/)[0]));return await state();}
 return {results,check,state,field,button,tabTo,combo};
}
