/* mimic — suavidade.
   Rolagem vertical com a roda do mouse com desaceleração (como Steam Big Picture/PS5), sem o "pulo" de fileira em
   fileira. Teclado e controle continuam com o encaixe por fileira (cada seta = uma fileira inteira, sempre alinhada).
   Desligado quando o Windows pede "reduzir movimento". Só age na área das fileiras (#shelves). */
(function(){
 'use strict';
 /* Preferência do mimic (Configurações › Avançado): 'on' (padrão) = sempre suave · 'auto' = segue o 'Mostrar animações' do Windows · 'off' = sem animações */
 const mq=matchMedia('(prefers-reduced-motion: reduce)');
 // PC fraco (2 núcleos ou até 2 GB de memória): começa com as animações desligadas; o jogador pode ligar nas Configurações
 const weak=(navigator.hardwareConcurrency||4)<=2||(navigator.deviceMemory||8)<=2;
 const pref=()=>{try{return localStorage.getItem('arcade_motion')||(weak?'off':'on')}catch(e){return weak?'off':'on'}};
 const reduce={get matches(){const p=pref();return p==='off'||(p==='auto'&&mq.matches)}};
 const apply=()=>document.documentElement.classList.toggle('reduce-motion',reduce.matches);
 apply();mq.addEventListener&&mq.addEventListener('change',apply);
 window.HubMotion={reduced:()=>reduce.matches,get:pref,set:v=>{try{localStorage.setItem('arcade_motion',v)}catch(e){}apply()},stop:()=>stopWheel()};
 /* Tamanho do texto (Configurações): o programa aplica o zoom da página inteira (a tela se reorganiza, nada fica cortado) */
 const zget=()=>{try{const v=localStorage.getItem('arcade_text_zoom');return ['1','1.15','1.3'].includes(v)?v:'1'}catch(e){return '1'}};
 const zapply=()=>{if(typeof bridgeRequest==='function')bridgeRequest('/window/zoom',{factor:zget()}).catch(()=>{})};
 window.hubTextZoom={get:zget,set:v=>{try{localStorage.setItem('arcade_text_zoom',v)}catch(e){}zapply();setTimeout(()=>{try{alignShelf&&document.activeElement?.closest?.('.tile')&&alignShelf(document.activeElement,'instant')}catch(_){}},300)}};
 if(zget()!=='1')setTimeout(zapply,1500);
 let el=null,target=0,anim=0,idle=0,quietUntil=0;
 /* Troca de página/voltar ao topo: para a rolagem da roda que ainda estava acontecendo e ignora a roda por um instante,
    senão o "embalo" da rolagem anterior continua na página nova e tira o jogador do topo. */
 function stopWheel(){if(anim){cancelAnimationFrame(anim);anim=0}target=0;el=null;quietUntil=performance.now()+400;const s=document.getElementById('shelves');if(s)s.classList.remove('wheeling')}
 // se a rolagem ficar abaixo de ~30 quadros por segundo de forma constante, passa para a rolagem simples (uma vez) e avisa
 let slowFrames=0,frames=0,lastT=0;
 function watchSpeed(now){
  if(lastT){const dt=now-lastT;frames++;if(dt>34)slowFrames++;
   if(frames>=90){if(slowFrames/frames>0.6){try{if(!localStorage.getItem('arcade_motion')){localStorage.setItem('arcade_motion','off');apply();if(typeof toast==='function')toast('Este PC está com dificuldade nas animações: deixei a rolagem simples. Dá para ligar de novo nas Configurações.')}}catch(_){}}frames=-1e9}}
  lastT=now;
 }
 function step(now){
  watchSpeed(now||performance.now());
  const d=target-el.scrollTop;
  if(Math.abs(d)<0.5){el.scrollTop=target;anim=0;return}
  el.scrollTop+=d*0.18;   // aproxima 18% por quadro: começa rápido e chega devagar
  anim=requestAnimationFrame(step);
 }
 function onWheel(e){
  const s=e.currentTarget;
  if(performance.now()<quietUntil){e.preventDefault();return}   // acabou de trocar de página: descarta o embalo da roda
  if(reduce.matches||e.ctrlKey||e.shiftKey||Math.abs(e.deltaX)>Math.abs(e.deltaY))return;   // Shift = para os lados (nativo)
  // dentro de algo que rola sozinho (gaveta, lista com barra) deixa o navegador cuidar
  for(let n=e.target;n&&n!==s;n=n.parentElement){if(n.scrollHeight>n.clientHeight+2&&/(auto|scroll)/.test(getComputedStyle(n).overflowY))return}
  e.preventDefault();
  const px=e.deltaY*(e.deltaMode===1?40:e.deltaMode===2?s.clientHeight:1);
  if(!anim||el!==s){el=s;target=s.scrollTop}
  target=Math.max(0,Math.min(s.scrollHeight-s.clientHeight,target+px));
  s.classList.add('wheeling');
  if(!anim){lastT=0;anim=requestAnimationFrame(step)}
  clearTimeout(idle);idle=setTimeout(()=>{if(!anim)s.classList.remove('wheeling');else{const w=()=>anim?setTimeout(w,60):s.classList.remove('wheeling');w()}},180);
 }
 // teclado/controle: para a animação da roda e volta o encaixe por fileira
 addEventListener('keydown',()=>{if(anim){cancelAnimationFrame(anim);anim=0}if(el)el.classList.remove('wheeling')},true);
 const attach=()=>{const s=document.getElementById('shelves');if(!s)return setTimeout(attach,400);if(!s.__smooth){s.__smooth=1;s.addEventListener('wheel',onWheel,{passive:false})}};
 attach();

 /* Animação de "pronto" quando um port termina de instalar: o card e o botão JOGAR brilham uma vez. */
 window.HubCelebrate=function(ids){
  if(reduce.matches)return;
  setTimeout(()=>{
   for(const id of ids){document.querySelectorAll('.tile[data-id="'+CSS.escape(id)+'"]').forEach(t=>{t.classList.remove('just-done');void t.offsetWidth;t.classList.add('just-done');setTimeout(()=>t.classList.remove('just-done'),1600)})}
   const c=document.querySelector('#hero .cta-main');if(c){c.classList.add('just-done');setTimeout(()=>c.classList.remove('just-done'),1600)}
  },120);
 };
})();
