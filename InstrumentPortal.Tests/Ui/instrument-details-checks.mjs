// Runs only through the provided cua_repl tab; all page evaluation is read-only DOM inspection.
export async function checkInstrumentDetails(tab,fixtures,scales){
 const results=[];const check=(ok,name)=>{if(!ok)throw new Error(name);results.push({name,passed:true});};
 const state=()=>tab.getAXState({emit:false,disableDiffing:true});
 const base='http://127.0.0.1:5084';
 async function open(record){await tab.goto(base+'/instrumentos/'+record.id);await tab.playwright.getByRole('tab',{name:'Visão geral',exact:true}).waitFor({state:'visible'});await state();}
 async function panel(name){await tab.playwright.getByRole('tab',{name,exact:true}).click();return state();}
 async function button(name){await tab.playwright.getByText(name,{exact:true}).click();return state();}
 async function select(label){let ax=await state();let line=ax.split('\n').find(l=>l.includes('combo box (collapsed) Description: Exibir alarmes,'));if(!line)throw new Error('Alarm filter missing');await tab.click(Number(line.trim().match(/^\d+/)[0]));ax=await state();line=ax.split('\n').find(l=>l.includes('Value: '+label+', ID:'));if(!line)throw new Error('Filter option missing: '+label);await tab.click(Number(line.trim().match(/^\d+/)[0]));await state();}
 async function summaryCount(){return await tab.playwright.evaluate(()=>document.querySelectorAll('.details-alarm-summary').length);}
 await open(fixtures[0]);check((await state()).includes('Nenhuma relação ativa cadastrada'),'empty instrument overview has no invented relations');
 await panel('Alarmes e ações');check((await state()).includes('Nenhum alarme cadastrado'),'empty alarm state displayed');
 await panel('Documentação');check((await state()).includes('Nenhum documento associado'),'empty document state displayed');
 await panel('Apoio ao planejamento');check((await state()).includes('Nenhuma fotografia cadastrada'),'empty photograph state displayed');
 check((await tab.playwright.evaluate(()=>[...document.querySelectorAll('.assessment')].map(e=>e.textContent))).every(s=>s==='Não avaliado'),'unassessed planning stays unassessed');
 await open(fixtures[1]);await panel('Alarmes e ações');check(await summaryCount()===3,'all alarms include disabled entries');
 await select('Somente habilitados');check(await summaryCount()===2,'enabled filter');await select('Somente desabilitados');check(await summaryCount()===1,'disabled filter');
 await button('Expandir todos');check((await state()).includes('não participam da matriz'),'disabled action config clearly marked inactive');check((await state()).includes('Parar equipamento'),'disabled configured action remains consultable');
 await select('Somente com ações vinculadas');check(await summaryCount()===2,'linked filter includes configured disabled alarm');
 await select('Todos os alarmes');await button('Expandir todos');check((await state()).includes('Possível inconsistência'),'visible command-description review warning');
 check((await tab.playwright.evaluate(()=>document.querySelectorAll('#details-panel-1 tbody tr').length))===2,'expanded tables contain only configured action rows');
 await panel('Documentação');let docState=await state();check(docState.includes('Não informado')&&!docState.includes('01/01/0001'),'missing dates never show year one');check(docState.includes('2026'),'known date displayed');
 check((await tab.playwright.evaluate(()=>document.querySelectorAll('#details-panel-2 a').length))===1,'attached document has open and download links');
 await panel('Apoio ao planejamento');let assessments=await tab.playwright.evaluate(()=>[...document.querySelectorAll('.assessment')].map(e=>e.textContent));check(assessments.join('|')==='Sim|Não|Não avaliado','planning shows all three explicit states');
 check((await tab.playwright.evaluate(()=>document.querySelector('.details-photos img')?.getAttribute('alt')))?.includes('Localização'),'location photograph has descriptive alternative text');
 await panel('Alarmes e ações');check((await state()).includes('Possível inconsistência'),'tab switch preserves expanded alarm state');
 await tab.playwright.getByRole('tab',{name:'Visão geral',exact:true}).press('End');await state();check((await tab.playwright.evaluate(()=>document.querySelector('[role=tab][aria-selected=true]')?.textContent))==='Apoio ao planejamento','keyboard End selects last tab');
 await tab.playwright.getByRole('tab',{name:'Apoio ao planejamento',exact:true}).press('Home');await state();check((await tab.playwright.evaluate(()=>document.querySelector('[role=tab][aria-selected=true]')?.textContent))==='Visão geral','keyboard Home selects first tab');
 await tab.playwright.getByText('Editar instrumento',{exact:true}).click();await tab.playwright.getByRole('tab',{name:'Dados gerais',exact:true}).waitFor({state:'visible'});await state();check((await tab.playwright.evaluate(()=>location.pathname))==='/cadastro/'+fixtures[1].id,'Edit opens corresponding instrument');
 await open(fixtures[1]);await tab.playwright.getByText('Ver na matriz',{exact:true}).click();await state();check((await state()).includes('2  causas ·  1  efeitos ·  1  relações'),'matrix auto queries saved active graph relations');check((await tab.playwright.evaluate(()=>new URL(location.href).searchParams.get('tag')))===fixtures[1].tag,'matrix receives exact TAG');
 for(const fixture of scales){await open(fixture);await panel('Alarmes e ações');check(await summaryCount()===fixture.alarms.length,'scale '+fixture.alarms.length+' alarm summaries');await button('Expandir todos');check((await tab.playwright.evaluate(()=>document.querySelectorAll('#details-panel-1 tbody tr').length))===fixture.connections.length,'scale '+fixture.alarms.length+'/'+fixture.connections.length+' action tables');await button('Recolher todos');check((await tab.playwright.evaluate(()=>document.querySelectorAll('#details-panel-1 tbody tr').length))===0,'scale '+fixture.alarms.length+' collapse unloads table DOM');}
 return {results,open,panel,select,state};
}
