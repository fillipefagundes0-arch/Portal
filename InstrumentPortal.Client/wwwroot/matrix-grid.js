let nextGridId=0;
const instances = new WeakMap();
export function create(root,data,options,receiver){ instances.get(root)?.dispose(); const g=new MatrixGrid(root,data,options,receiver);instances.set(root,g); }
export function update(root,data,options){instances.get(root)?.update(data,options);}
export function start(root){instances.get(root)?.scroll.scrollTo({top:0,left:0,behavior:matchMedia('(prefers-reduced-motion: reduce)').matches?'instant':'smooth'});}
export function fit(root){return instances.get(root)?.fit()??100;}
export function dispose(root){instances.get(root)?.dispose();instances.delete(root);}
class MatrixGrid {
 constructor(root,data,options,receiver){
  this.root=root;this.id="mx-"+(++nextGridId);this.receiver=receiver;this.selected=null;this.hover=null;this.nodes=new Map();this.rowNodes=new Map();this.frame=0;
  root.innerHTML='<div class="mx-scroll"><div class="mx-space"></div></div><div class="mx-rows"></div><div class="mx-columns"></div><div class="mx-corner">Causas / condições</div>';
  this.scroll=root.querySelector('.mx-scroll');this.space=root.querySelector('.mx-space');this.rows=root.querySelector('.mx-rows');this.columns=root.querySelector('.mx-columns');this.columns.setAttribute('role','row');this.columns.setAttribute('aria-rowindex','1');const corner=root.querySelector('.mx-corner');corner.id=this.id+'-corner';corner.setAttribute('role','columnheader');corner.setAttribute('aria-colindex','1');this.columns.setAttribute('aria-owns',corner.id);
  this.onScroll=()=>{if(!this.frame)this.frame=requestAnimationFrame(()=>{this.frame=0;this.render();});};
  this.onKey=e=>this.key(e);this.onClick=e=>{const cell=e.target.closest('[data-cell]');if(cell)this.select(+cell.dataset.r,+cell.dataset.c,true);};
  this.onHover=e=>{const cell=e.target.closest('[data-cell]');this.hover=cell?[+cell.dataset.r,+cell.dataset.c]:null;this.highlight();};
  this.onLeave=()=>{this.hover=null;this.highlight();};
  this.scroll.addEventListener('scroll',this.onScroll,{passive:true});root.addEventListener('keydown',this.onKey);root.addEventListener('click',this.onClick);root.addEventListener('pointerover',this.onHover);root.addEventListener('pointerleave',this.onLeave);
  this.observer=new ResizeObserver(()=>this.render());this.observer.observe(root);this.update(data,options);
 }
 update(data,options){
  const old=this.dim;const x=old?this.scroll.scrollLeft/old.w:0,y=old?this.scroll.scrollTop/old.h:0;
  const signature=JSON.stringify(data);if(this.signature!==signature){this.signature=signature;this.data=data;this.links=new Set(data.cells.map(c=>JSON.stringify([c.causeId,c.effectCode])));this.selected=null;}
  this.options=options;const base=options.density==='Compacta'?[112,28,240,72,11]:options.density==='Detalhada'?[176,52,330,124,14]:[136,36,280,90,12];const z=options.zoom/100;
  this.dim={w:base[0]*z,h:base[1]*z,l:base[2]*z,t:base[3]*z,f:Math.max(10,base[4]*z)};
  const d=this.dim;this.root.style.setProperty('--mx-label',d.l+'px');this.root.style.setProperty('--mx-head',d.t+'px');this.root.style.fontSize=d.f+'px';
  this.root.setAttribute('aria-rowcount',data.causes.length+1);this.root.setAttribute('aria-colcount',data.effects.length+1);
  this.space.style.width=(d.l+data.effects.length*d.w)+'px';this.space.style.height=(d.t+data.causes.length*d.h)+'px';
  this.nodes.clear();this.rowNodes.clear();this.space.replaceChildren();this.scroll.scrollLeft=x*d.w;this.scroll.scrollTop=y*d.h;this.render();
 }
 linked(r,c){return this.links.has(JSON.stringify([this.data.causes[r].id,this.data.effects[c].code]));}
 render(){
  if(!this.dim)return;const d=this.dim,s=this.scroll;
  this.root.style.setProperty('--mx-bar-x',(s.offsetHeight-s.clientHeight)+'px');this.root.style.setProperty('--mx-bar-y',(s.offsetWidth-s.clientWidth)+'px');
  const r0=Math.max(0,Math.floor((s.scrollTop-d.t)/d.h)-1),r1=Math.min(this.data.causes.length,Math.ceil((s.scrollTop+s.clientHeight)/d.h)+1);
  const c0=Math.max(0,Math.floor((s.scrollLeft-d.l)/d.w)-1),c1=Math.min(this.data.effects.length,Math.ceil((s.scrollLeft+s.clientWidth)/d.w)+1);const keep=new Set();
  for(let r=r0;r<r1;r++)for(let c=c0;c<c1;c++){
   const linked=this.linked(r,c);if(this.options.relatedCells&&!linked)continue;const key=r+':'+c;keep.add(key);let b=this.nodes.get(key);
   if(!b){b=document.createElement('button');b.type='button';b.className='mx-cell';b.dataset.cell=key;b.dataset.r=r;b.dataset.c=c;b.setAttribute('role','gridcell');b.setAttribute('aria-rowindex',r+2);b.setAttribute('aria-colindex',c+2);b.tabIndex=-1;
    const cause=this.data.causes[r],effect=this.data.effects[c];b.title=`${cause.code} — ${cause.description}\n${effect.equipment||effect.code} — ${[effect.actionType,effect.operation,effect.description].filter(Boolean).join(" · ")}\n${linked?'Relação cadastrada':'Sem relação cadastrada'}`;b.setAttribute('aria-label',b.title);b.textContent=linked?'●':'—';b.classList.toggle('linked',linked);let row=this.rowNodes.get(r);if(!row){row=document.createElement('div');row.setAttribute('role','row');row.setAttribute('aria-rowindex',r+2);row.setAttribute('aria-owns',this.id+'-r-'+r);row.style.display='contents';this.space.append(row);this.rowNodes.set(r,row);}row.append(b);this.nodes.set(key,b);}
   Object.assign(b.style,{left:(d.l+c*d.w)+'px',top:(d.t+r*d.h)+'px',width:d.w+'px',height:d.h+'px'});
  }
  for(const [key,b]of this.nodes)if(!keep.has(key)){b.remove();this.nodes.delete(key);}
  for(const [r,row]of this.rowNodes)if(!row.childElementCount){row.remove();this.rowNodes.delete(r);}this.rows.replaceChildren();for(let r=r0;r<r1;r++){const a=this.data.causes[r],el=document.createElement('div');el.className='mx-row';el.dataset.r=r;el.setAttribute('role','rowheader');el.id=this.id+'-r-'+r;el.setAttribute('aria-colindex','1');el.title=`${a.code} — ${a.description} | ${a.instrument}`;el.textContent=`${a.code} · ${a.description}`;Object.assign(el.style,{top:(r*d.h-s.scrollTop)+'px',height:d.h+'px'});this.rows.append(el);}
  this.columns.replaceChildren();for(let c=c0;c<c1;c++){const a=this.data.effects[c],el=document.createElement('div');el.className='mx-column';el.dataset.c=c;el.setAttribute('role','columnheader');el.setAttribute('aria-colindex',c+2);el.title=(a.equipment||a.code)+' — '+[a.actionType,a.operation,a.description].filter(Boolean).join(' · ');const strong=document.createElement('strong');strong.textContent=a.equipment||a.code;const span=document.createElement('span');span.textContent=[a.actionType,a.operation,a.description].filter(Boolean).join(' · ');el.append(strong,span);Object.assign(el.style,{left:(c*d.w-s.scrollLeft)+'px',width:d.w+'px'});this.columns.append(el);}
  this.highlight();
 }
 highlight(){const p=this.hover??this.selected;for(const b of this.nodes.values()){const r=+b.dataset.r,c=+b.dataset.c,selected=this.selected?.[0]===r&&this.selected?.[1]===c;b.classList.toggle('axis',!!p&&(p[0]===r||p[1]===c));b.classList.toggle('selected',selected);b.classList.toggle('hovered',this.hover?.[0]===r&&this.hover?.[1]===c);b.setAttribute('aria-selected',String(selected));b.tabIndex=selected?0:-1;}
  for(const el of this.rows.children)el.classList.toggle('axis',p?.[0]===+el.dataset.r);for(const el of this.columns.children)el.classList.toggle('axis',p?.[1]===+el.dataset.c);
 }
 select(r,c,notify){this.selected=[r,c];this.highlight();if(notify)this.receiver.invokeMethodAsync('SelectCell',this.data.causes[r].id,this.data.effects[c].code,r+1,c+1);}
 key(e){if(!['ArrowDown','ArrowUp','ArrowLeft','ArrowRight','Home','End'].includes(e.key)||!this.data.causes.length||!this.data.effects.length)return;e.preventDefault();let [r,c]=this.selected??[0,0];const lastR=this.data.causes.length-1,lastC=this.data.effects.length-1;
  if(e.key==='ArrowDown')r++;if(e.key==='ArrowUp')r--;if(e.key==='ArrowRight')c++;if(e.key==='ArrowLeft')c--;if(e.key==='Home'){c=0;if(e.ctrlKey)r=0;}if(e.key==='End'){c=lastC;if(e.ctrlKey)r=lastR;}r=Math.max(0,Math.min(lastR,r));c=Math.max(0,Math.min(lastC,c));
  if(this.options.relatedCells&&!this.linked(r,c)){const step=['ArrowUp','ArrowLeft','Home'].includes(e.key)?-1:1;let i=r*this.data.effects.length+c;while(i>=0&&i<this.data.causes.length*this.data.effects.length&&!this.linked(Math.floor(i/this.data.effects.length),i%this.data.effects.length))i+=step;if(i<0||i>=this.data.causes.length*this.data.effects.length)return;r=Math.floor(i/this.data.effects.length);c=i%this.data.effects.length;}
  const d=this.dim,s=this.scroll;let left=s.scrollLeft,top=s.scrollTop;if(c*d.w<left)left=c*d.w;if(d.l+(c+1)*d.w>left+s.clientWidth)left=d.l+(c+1)*d.w-s.clientWidth;if(r*d.h<top)top=r*d.h;if(d.t+(r+1)*d.h>top+s.clientHeight)top=d.t+(r+1)*d.h-s.clientHeight;s.scrollTo({left,top,behavior:'instant'});this.render();this.select(r,c,true);this.nodes.get(r+':'+c)?.focus({preventScroll:true});
 }
 fit(){const base=this.options.density==='Compacta'?112:this.options.density==='Detalhada'?176:136;const label=this.options.density==='Compacta'?240:this.options.density==='Detalhada'?330:280;return Math.max(50,Math.min(150,Math.floor(this.scroll.clientWidth/(label+Math.max(1,this.data.effects.length)*base)*100)));}
 dispose(){cancelAnimationFrame(this.frame);this.observer.disconnect();this.scroll.removeEventListener('scroll',this.onScroll);this.root.removeEventListener('keydown',this.onKey);this.root.removeEventListener('click',this.onClick);this.root.removeEventListener('pointerover',this.onHover);this.root.removeEventListener('pointerleave',this.onLeave);this.root.replaceChildren();}
}





