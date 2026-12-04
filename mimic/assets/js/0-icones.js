/* mimic — ícones de linha no mesmo estilo da barra lateral (24×24, traço 1,8, cantos arredondados, cor do texto).
   HubIcon('nome') devolve o SVG; HubIcon.fix(html) troca os emojis antigos pelos ícones (só no texto, nunca dentro das tags). */
(function(){
 'use strict';
 const P={
  puzzle:'<path d="M9 4.5h2.2a1.8 1.8 0 1 1 3.6 0H18a1 1 0 0 1 1 1v3.2a1.8 1.8 0 1 0 0 3.6V16a1 1 0 0 1-1 1h-3.2a1.8 1.8 0 1 0-3.6 0H6a1 1 0 0 1-1-1v-3.7a1.8 1.8 0 1 0 0-3.6V5.5a1 1 0 0 1 1-1z"/>',
  gamepad:'<path d="M6 8h12a4 4 0 0 1 4 4v1a4 4 0 0 1-7 2.6l-.6-.6H9.6l-.6.6A4 4 0 0 1 2 13v-1a4 4 0 0 1 4-4z"/><path d="M7 11v3M5.5 12.5h3M16 11.5h.01M18 13.5h.01"/>',
  newrel:'<path d="M12 4v10M7.5 9.5 12 14l4.5-4.5"/><path d="M5 19h14"/>',
  flame:'<path d="M12 3c.8 3.2 4.8 5.2 4.8 9.8a4.8 4.8 0 0 1-9.6 0c0-2.1.9-3.5 2.2-4.6.2 1.6 1 2.6 2.1 3.1C10.6 9 10.9 6 12 3z"/>',
  radar:'<circle cx="12" cy="12" r="9"/><circle cx="12" cy="12" r="4.5"/><path d="M12 12l5.5-5.5"/>',
  sparkle:'<path d="M12 3.5l1.7 5.1 5.1 1.7-5.1 1.7L12 17.1l-1.7-5.1-5.1-1.7 5.1-1.7z"/><path d="M18.5 15.5l.7 2 2 .7-2 .7-.7 2-.7-2-2-.7 2-.7z"/>',
  check:'<circle cx="12" cy="12" r="9"/><path d="M8 12.4l2.8 2.8L16.2 9.8"/>',
  flask:'<path d="M9.5 3.5h5M10.5 3.5v5.2L5.4 17.6A2 2 0 0 0 7.1 20.5h9.8a2 2 0 0 0 1.7-2.9L13.5 8.7V3.5"/><path d="M7.4 14.5h9.2"/>',
  bell:'<path d="M6.5 16v-4.5a5.5 5.5 0 0 1 11 0V16l1.5 2h-14z"/><path d="M10 20.5a2 2 0 0 0 4 0"/>',
  belloff:'<path d="M6.5 16v-4.5a5.5 5.5 0 0 1 9.2-4.1M17.5 11.5V16l1.5 2H8"/><path d="M10 20.5a2 2 0 0 0 4 0M4 4l16 16"/>',
  search:'<circle cx="11" cy="11" r="6.5"/><path d="M16 16l4.5 4.5"/>',
  folder:'<path d="M3.5 7.5a2 2 0 0 1 2-2h3.8l2 2h7.2a2 2 0 0 1 2 2v7.5a2 2 0 0 1-2 2h-13a2 2 0 0 1-2-2z"/>',
  trash:'<path d="M4.5 7h15M9.5 7V4.5h5V7M6.5 7l.8 12.5h9.4L17.5 7M10.2 10.5v6M13.8 10.5v6"/>',
  gear:'<circle cx="12" cy="12" r="3"/><path d="M12 2.8v2.4M12 18.8v2.4M2.8 12h2.4M18.8 12h2.4M5.5 5.5l1.7 1.7M16.8 16.8l1.7 1.7M5.5 18.5l1.7-1.7M16.8 7.2l1.7-1.7"/>',
  clock:'<circle cx="12" cy="13" r="7.5"/><path d="M12 9.5V13l2.5 1.8M9.5 2.8h5"/>',
  hourglass:'<path d="M7 3.5h10M7 20.5h10M8 3.5c0 4.6 8 4.6 8 8.5s-8 3.9-8 8.5M16 3.5c0 4.6-8 4.6-8 8.5s8 3.9 8 8.5"/>',
  trophy:'<path d="M8 4.5h8v5a4 4 0 0 1-8 0z"/><path d="M8 6.5H5.2a2.8 2.8 0 0 0 2.9 3.6M16 6.5h2.8a2.8 2.8 0 0 1-2.9 3.6M12 13.5v3.5M8.5 20h7M9.5 17h5v3h-5z"/>',
  camera:'<path d="M4 8.5a1.5 1.5 0 0 1 1.5-1.5h2.3L9.3 5h5.4l1.5 2h2.3A1.5 1.5 0 0 1 20 8.5v9a1.5 1.5 0 0 1-1.5 1.5h-13A1.5 1.5 0 0 1 4 17.5z"/><circle cx="12" cy="13" r="3.3"/>',
  bot:'<rect x="5.5" y="8" width="13" height="10.5" rx="2.5"/><path d="M12 8V4.5M10 4.5h4M9.5 12.5h.01M14.5 12.5h.01M9.5 15.5h5M3.5 12v3M20.5 12v3"/>',
  archive:'<rect x="3.5" y="4.5" width="17" height="4.5" rx="1"/><path d="M5.5 9v9.5a1 1 0 0 0 1 1h11a1 1 0 0 0 1-1V9M10 13h4"/>',
  one:'<circle cx="12" cy="12" r="9"/><path d="M10.5 9.2 12.6 7.8V16.5"/>',
  monitor:'<rect x="3.5" y="4.5" width="17" height="11.5" rx="2"/><path d="M8.5 20h7M12 16v4"/>',
  shield:'<path d="M12 3.5l7 2.8v5.2c0 4.3-2.9 7.6-7 9-4.1-1.4-7-4.7-7-9V6.3z"/><path d="M9 12l2.2 2.2L15.2 10"/>',
  heart:'<path d="M12 19.5s-7-4.3-7-9.4A3.9 3.9 0 0 1 12 8a3.9 3.9 0 0 1 7 2.1c0 5.1-7 9.4-7 9.4z"/>',
  speaker:'<path d="M4.5 9.5h3.5l4.5-3.8v12.6L8 14.5H4.5z"/><path d="M15.5 9a4.5 4.5 0 0 1 0 6M18.2 6.5a8 8 0 0 1 0 11"/>',
  speakerlow:'<path d="M4.5 9.5h3.5l4.5-3.8v12.6L8 14.5H4.5z"/><path d="M15.5 9a4.5 4.5 0 0 1 0 6"/>',
  mute:'<path d="M4.5 9.5h3.5l4.5-3.8v12.6L8 14.5H4.5z"/><path d="M16 9.5l5 5M21 9.5l-5 5"/>',
  cloud:'<path d="M7 18.5h10a4.2 4.2 0 0 0 .6-8.4A6 6 0 0 0 6.1 9.2 4.7 4.7 0 0 0 7 18.5z"/>',
  bolt:'<path d="M13 3 5.5 13.5h6L10.5 21 18 10.5h-6z"/>',
  warn:'<path d="M12 4 21 19.5H3z"/><path d="M12 10v4.5M12 17.2h.01"/>'
 };
 const DOT={'🟢':'#4ade80','🟡':'#facc15','🟠':'#fb923c','🔴':'#f87171','⚪':'#9ca3af'};
 const MAP={'🧩':'puzzle','🎮':'gamepad','🕹':'gamepad','🆕':'newrel','🔥':'flame','📡':'radar','✨':'sparkle','✔':'check','🧪':'flask','🔔':'bell','🔕':'belloff',
  '🔍':'search','📂':'folder','📁':'folder','🗑':'trash','⚙':'gear','⏱':'clock','⏳':'hourglass','🏆':'trophy','📷':'camera','🤖':'bot','🗄':'archive','①':'one',
  '🖥':'monitor','💾':'shield','❤':'heart','🔊':'speaker','🔉':'speakerlow','🔇':'mute','☁':'cloud','⚡':'bolt','⚠':'warn'};
 function icon(name,cls){return P[name]?'<svg class="hi'+(cls?' '+cls:'')+'" viewBox="0 0 24 24" aria-hidden="true">'+P[name]+'</svg>':''}
 const keys=Object.keys(MAP).concat(Object.keys(DOT)).sort((a,b)=>b.length-a.length).map(k=>k.replace(/[.*+?^${}()|[\]\\]/g,'\\$&'));
 const rx=new RegExp('('+keys.join('|')+')\\uFE0F?','g');
 // troca só no texto (fora de <tags>), para não estragar atributos como title="…"
 function fix(html){
  const s=String(html==null?'':html);
  if(!rx.test(s)){rx.lastIndex=0;return s}rx.lastIndex=0;
  return s.split(/(<[^>]*>)/).map(part=>part.startsWith('<')?part:part.replace(rx,(m,e)=>DOT[e]?'<span class="hi-dot" style="--c:'+DOT[e]+'"></span>':icon(MAP[e]))).join('');
 }
 icon.fix=fix;icon.has=n=>!!P[n];

 /* Troca nos nós de texto já na tela (botões com textContent, avisos, painel de cima…). Não recria elementos,
    então eventos e foco continuam como estavam. Ignora campos e listas de opções, onde SVG não aparece. */
 const SKIP=new Set(['OPTION','TEXTAREA','SCRIPT','STYLE','TITLE','INPUT','SELECT','CODE','KBD']);
 function fixNode(root){
  if(!root)return;
  if(root.nodeType===3){swap(root);return}
  if(root.nodeType!==1||SKIP.has(root.tagName))return;
  const w=document.createTreeWalker(root,NodeFilter.SHOW_TEXT,{acceptNode:n=>{rx.lastIndex=0;return n.parentNode&&!SKIP.has(n.parentNode.nodeName)&&rx.test(n.data)?NodeFilter.FILTER_ACCEPT:NodeFilter.FILTER_SKIP}});
  const list=[];let n;while((n=w.nextNode()))list.push(n);
  list.forEach(swap);
 }
 function swap(t){
  rx.lastIndex=0;if(!t.parentNode||SKIP.has(t.parentNode.nodeName)||!rx.test(t.data))return;rx.lastIndex=0;
  const tpl=document.createElement('template');
  tpl.innerHTML=t.data.replace(/[&<>]/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;'}[c])).replace(rx,(m,e)=>DOT[e]?'<span class="hi-dot" style="--c:'+DOT[e]+'"></span>':icon(MAP[e]));
  t.parentNode.replaceChild(tpl.content,t);
 }
 icon.fixNode=fixNode;
 window.HubIcon=icon;

 const start=()=>{
  fixNode(document.body);
  const quick=new RegExp(rx.source);   // teste barato no texto inteiro antes de percorrer os nós
  new MutationObserver(ms=>{for(const m of ms)for(const n of m.addedNodes){if((n.nodeType===1||n.nodeType===3)&&quick.test(n.textContent||''))fixNode(n)}})
   .observe(document.body,{childList:true,subtree:true});
 };
 if(document.body)start();else document.addEventListener('DOMContentLoaded',start);
})();
