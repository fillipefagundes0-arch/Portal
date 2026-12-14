// Executed with a CUA tab pointed at the isolated fixture. No database access.
export async function runMatrixChecks(tab) {
 const results=[];
 const read=()=>tab.playwright.evaluate(()=>{
  const root=document.querySelector('.mx-grid'),b=root.querySelector('.mx-cell.selected');
  const r=b&&root.querySelector(`.mx-row[data-r="${b.dataset.r}"]`),c=b&&root.querySelector(`.mx-column[data-c="${b.dataset.c}"]`);
  return {status:document.querySelector('#status').textContent,cells:root.querySelectorAll('.mx-cell').length,possible:(+root.getAttribute('aria-rowcount')-1)*(+root.getAttribute('aria-colcount')-1),alignment:b?[b.getBoundingClientRect().top-r.getBoundingClientRect().top,b.getBoundingClientRect().left-c.getBoundingClientRect().left]:null,overflow:document.body.scrollHeight>innerHeight,selected:b?[+b.dataset.r,+b.dataset.c]:null};
 });
 function check(ok,message){if(!ok)throw new Error(message);}
 for(const size of ['20x10','100x50','300x150','500x300']){
  await tab.playwright.getByRole('button',{name:size,exact:true}).click();const initial=await read();check(!initial.overflow,'Document overflow '+size);check(initial.cells<1000,'Unbounded DOM '+size);results.push({size,...initial});
  await tab.playwright.getByRole('grid').press('Control+End');const end=await read();const [rows,cols]=size.split('x').map(Number);check(end.selected[0]===rows-1&&end.selected[1]===cols-1,'End navigation '+size);check(end.alignment.every(x=>Math.abs(x)<0.5),'Header alignment '+size);
  await tab.playwright.getByRole('grid').press('Control+Home');check((await read()).selected.every(x=>x===0),'Home navigation '+size);
 }
 for(const zoom of [50,100,150]){await tab.playwright.getByRole('button',{name:zoom+'%',exact:true}).click();await tab.playwright.getByRole('grid').press('Control+End');const value=await read();check(value.alignment.every(x=>Math.abs(x)<0.5),'Zoom alignment '+zoom);results.push({zoom,...value});}
 for(const density of ['Compacta','Normal','Detalhada']){await tab.playwright.getByRole('combobox').selectOption(density);await tab.playwright.getByRole('grid').press('Control+Home');await tab.playwright.getByRole('grid').press('ArrowRight');await tab.playwright.getByRole('grid').press('ArrowDown');const value=await read();check(value.selected[0]===1&&value.selected[1]===1,'Arrow navigation '+density);check(value.alignment.every(x=>Math.abs(x)<0.5),'Density alignment '+density);results.push({density,...value});}
 return results;
}
