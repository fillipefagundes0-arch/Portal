// Run in cua_repl with a new authenticated registration form. Does not save data.
export async function runPortalSmoke(tab){
 const passed=[];
 let state=await tab.getAXState({emit:false,disableDiffing:true});
 const tagLine=state.split('\n').find(line=>line.includes('text field')&&/Description: TAG(?:,|$)/.test(line));
 if(!tagLine)throw new Error('Open a new registration form before running this test');
 await tab.setValue(Number(tagLine.trim().split(' ')[0]),'PIT_211001');
 const heading=state.split('\n').find(line=>line.includes('heading Alarmes e ações'));
 await tab.click(Number(heading.trim().split(' ')[0]));state=await tab.getAXState({emit:false,disableDiffing:true});
 for(const code of ['PAHH','PAH','PAL','PALL'])if(!state.includes('Habilitar '+code+'_211001'))throw new Error('Missing preset '+code);
 passed.push('four editable pressure alarm presets suggested');
 const toggle=state.split('\n').find(line=>line.includes('checkbox')&&line.includes('Habilitar PAHH_211001'));
 await tab.click(Number(toggle.trim().split(' ')[0]));state=await tab.getAXState({emit:false,disableDiffing:true});
 for(let i=0;i<2;i++){
  const add=state.split('\n').find(line=>line.includes('button Adicionar ação a PAHH_211001'));
  await tab.click(Number(add.trim().split(' ')[0]));state=await tab.getAXState({emit:false,disableDiffing:true});
 }
 if(state.split('\n').filter(line=>line.includes('button Remover ação')).length!==2)throw new Error('Expected two actions under the same alarm');
 passed.push('one enabled alarm supports multiple actions');
 return {passed,at:new Date().toISOString()};
}

// Run with a registration form taller than the viewport. Does not submit the form.
export async function runScrollSmoke(tab){
 const viewport=await tab.playwright.evaluate(()=>({width:innerWidth,height:innerHeight}));
 await tab.scroll([viewport.width-40,viewport.height-100],'down',3);
 await tab.getAXState({emit:false});await tab.screenshot({fullPage:false});
 const result=await tab.playwright.evaluate(()=>{
  const save=[...document.querySelectorAll('fluent-button')].find(e=>e.textContent.includes('Salvar cadastro'));
  const box=save?.getBoundingClientRect();
  return {top:scrollY,saveVisible:!!box&&box.top>=0&&box.bottom<=innerHeight};
 });
 if(result.top<=0||!result.saveVisible)throw new Error('Long registration form cannot scroll to Save');
 return {passed:['long registration scrolls to the Save button'],...result};
}

// Run on the isolated test API with U-211 already registered. No instrument is saved.
export async function runTagAndUnitSmoke(tab){
 const passed=[];
 for(const [input,expected,prefix] of [['LI-211001','LI_211001','L'],['TI211002','TI_211002','T'],['PZI_211001','PZI_211001','PZ']]){
  let state=await tab.getAXState({emit:false,disableDiffing:true});
  const tag=state.split('\n').find(l=>l.includes('text field')&&/Description: TAG(?:,|$)/.test(l));
  const heading=state.split('\n').find(l=>l.includes('heading Alarmes e ações'));
  await tab.setValue(Number(tag.trim().split(' ')[0]),input);await tab.click(Number(heading.trim().split(' ')[0]));
  state=await tab.getAXState({emit:false,disableDiffing:true});
  if(!state.includes('Value: '+expected))throw new Error('Tag normalization failed');
  for(const level of ['HH','H','L','LL'])if(!state.includes('Habilitar '+prefix+'A'+level+'_'+expected.split('_')[1]))throw new Error('Missing alarm '+level);
  if(!state.split('\n').some(l=>l.includes('combo box')&&l.includes('Description: Unidade, Value: U-211')))throw new Error('Unit suggestion failed');
  passed.push(expected+' alarms and automatic U-211');
 }
 return {passed,at:new Date().toISOString()};
}
