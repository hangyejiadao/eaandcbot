(function(){
'use strict';
const KEY='chanlun-ui-theme';
const charts={
 dark:{mode:'dark',background:'#0f141b',text:'#93a0b3',grid:'#18202b',border:'#222b37',crosshair:'#6c7d97',crosshairLabel:'#2d3a50',upColor:'#f0616d',downColor:'#22ab94',volumeUpColor:'rgba(240,97,109,.32)',volumeDownColor:'rgba(34,171,148,.32)',stroke:'#8fb4ff',segment:'#f5b94a',center:'#8b93ff',selected:'#4cd6f0',centerFill:'rgba(139,147,255,.11)'},
 ink:{mode:'dark',background:'#141311',text:'#9a9283',grid:'#1f1d1a',border:'#2b2823',crosshair:'#8a8274',crosshairLabel:'#3a352e',upColor:'#e2574c',downColor:'#3fae8c',volumeUpColor:'rgba(226,87,76,.32)',volumeDownColor:'rgba(63,174,140,.32)',stroke:'#cfc6b6',segment:'#d9a54a',center:'#7f95c9',selected:'#f3d58a',centerFill:'rgba(127,149,201,.12)'},
 cyan:{mode:'light',background:'#fffdf8',text:'#6f6658',grid:'#f1ece2',border:'#e5ddcd',crosshair:'#8a8070',crosshairLabel:'#3d362d',upColor:'#c8392f',downColor:'#1d7f63',volumeUpColor:'rgba(200,57,47,.24)',volumeDownColor:'rgba(29,127,99,.24)',stroke:'#5a5248',segment:'#b9770c',center:'#4b6a99',selected:'#0e7490',centerFill:'rgba(75,106,153,.08)'}
};
let current='dark';
const THEMES=['dark','ink','cyan'],LABELS={dark:'石墨蓝',ink:'墨金',cyan:'宣纸'},META={dark:'#11161d',ink:'#151412',cyan:'#fffdf8'};
try{const saved=localStorage.getItem(KEY);if(THEMES.includes(saved))current=saved;}catch{}
function apply(value,persist=false){
 if(!THEMES.includes(value))return;
 const previous=current;current=value;document.documentElement.dataset.theme=value;
 const meta=document.querySelector('meta[name="theme-color"]');if(meta)meta.content=META[value];
 document.querySelectorAll('[data-theme-select]').forEach(select=>select.value=value);
 if(persist){try{localStorage.setItem(KEY,value);}catch{}if(previous!==value)window.Site?.track('theme_change');}
 if(previous!==value)window.dispatchEvent(new CustomEvent('chan-theme-change',{detail:{theme:value}}));
}
window.ChanTheme={get current(){return current;},get chart(){return charts[current];},chartFor:value=>charts[value]||charts[current],set:value=>apply(value,true)};
apply(current);
document.addEventListener('DOMContentLoaded',()=>{document.querySelectorAll('[data-theme-select]').forEach(select=>{
 // Hosted headers retain their account/search adaptation; upgrade options independently.
 select.replaceChildren(...THEMES.map(value=>{const option=document.createElement('option');option.value=value;option.textContent=LABELS[value];return option;}));
 select.value=current;select.addEventListener('change',()=>apply(select.value,true));
});});
window.addEventListener('storage',event=>{if(event.key===KEY&&THEMES.includes(event.newValue))apply(event.newValue);});
})();
