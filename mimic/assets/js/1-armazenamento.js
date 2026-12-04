/* Armazenamento em arquivo (%AppData%\ArcadeHub\store) quando rodando dentro do programa: sem o limite de ~5 MB do navegador. */
(function(){
 try{
  if(location.port!=='47831')return;
  var KEYS=['arcade_custom_games','arcade_libraries','arcade_emulator_profiles','arcade_game_launch_options','arcade_launchers','arcade_game_overrides','arcade_favorites','arcade_collections','arcade_cover_shapes','arcade_cover_ar_auto'];
  var xs=new XMLHttpRequest();xs.open('GET','/session',false);xs.send();
  var token=JSON.parse(xs.responseText).token;
  var cache={},timers={},proto=Storage.prototype,get=proto.getItem,set=proto.setItem,del=proto.removeItem,ls=window.localStorage;
  function call(m,k,body){var x=new XMLHttpRequest();x.open(m,'/store/'+(m==='GET'?'get':'set')+'?key='+k,false);x.setRequestHeader('X-Arcade-Token',token);x.send(body||null);return x}
  /* Uma fonte só: o arquivo. A cópia antiga que ficou no navegador é migrada (se o arquivo não existir)
     e apagada só depois que o arquivo confirmar que tem os dados — assim ela não "ressuscita" dados velhos. */
  KEYS.forEach(function(k){
   var x=call('GET',k),old=get.call(ls,k);
   if(x.status===200){cache[k]=x.responseText;if(old!==null)try{del.call(ls,k)}catch(e){}}
   else if(old!==null){cache[k]=old;try{var w=call('POST',k,old);if(w.status===200)del.call(ls,k)}catch(e){}}
  });
  /* Gravação em segundo plano; se falhar, tenta de novo (até 5 vezes) e avisa. */
  function flush(k,tries){
   clearTimeout(timers[k]);timers[k]=null;tries=tries||0;
   var body=cache[k],x=new XMLHttpRequest();x.open('POST','/store/set?key='+k,true);x.setRequestHeader('X-Arcade-Token',token);
   var retry=function(){if(cache[k]!==body)return;if(tries<4)timers[k]=setTimeout(function(){flush(k,tries+1)},1000*(tries+1));else console.warn('Não foi possível salvar '+k+' no arquivo.')};
   x.onload=function(){if(x.status!==200)retry()};x.onerror=retry;x.send(body);
  }
  function flushBeacon(){KEYS.forEach(function(k){if(timers[k]){clearTimeout(timers[k]);timers[k]=null;try{call('POST',k,cache[k])}catch(e){}}})}
  proto.getItem=function(k){if(this===ls&&KEYS.indexOf(k)>=0)return Object.prototype.hasOwnProperty.call(cache,k)?cache[k]:null;return get.call(this,k)};
  proto.setItem=function(k,v){if(this===ls&&KEYS.indexOf(k)>=0){cache[k]=String(v);if(timers[k])clearTimeout(timers[k]);timers[k]=setTimeout(function(){flush(k)},400);return}return set.call(this,k,v)};
  proto.removeItem=function(k){if(this===ls&&KEYS.indexOf(k)>=0){delete cache[k];var x=new XMLHttpRequest();x.open('POST','/store/set?key='+k,true);x.setRequestHeader('X-Arcade-Token',token);x.send('null');return}return del.call(this,k)};
  window.addEventListener('pagehide',flushBeacon);window.addEventListener('beforeunload',flushBeacon);
 }catch(e){console.warn('Armazenamento em arquivo indisponível; usando o navegador.',e)}
})();
