(function(){
 'use strict';
 // The hosted registration belongs to these official domains only.
 if(!['noahnan.cloud','www.noahnan.cloud'].includes(location.hostname))return;
 const footer=document.getElementById('siteFooter');
 if(footer){footer.hidden=false;document.body.classList.add('has-site-footer');}
})();
