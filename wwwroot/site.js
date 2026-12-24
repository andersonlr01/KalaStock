document.querySelectorAll('time').forEach(t=>t.textContent=new Date(t.dateTime).toLocaleString('en-US'));
const code=document.querySelector('[name=Code]'), hint=document.querySelector('#check');
let timer;
code?.addEventListener('input',()=>{
  clearTimeout(timer);
  const input=code.value.trim();
  hint.textContent='';
  if(![8,12,13,14].includes(input.length))return;
  timer=setTimeout(async()=>{
    try{
      const answer=await fetch('/api/gtin/'+encodeURIComponent(input));
      const data=await answer.json();
      if(input===code.value.trim())hint.textContent=data.valid?
        (data.product?'Assigned to: '+data.product.name:'Valid checksum'):'Invalid GTIN';
    }catch{hint.textContent='Check unavailable';}
  },250);
});
const numbers = new Intl.NumberFormat("en-US");
document.querySelectorAll(".num").forEach(el => el.textContent = numbers.format(Number(el.textContent)));
document.getElementById("today").textContent = new Date().toLocaleDateString("en-US", { dateStyle: "full" });
function highlight(){
  document.querySelectorAll("aside nav a").forEach(link => link.classList.toggle("active",link.hash === (location.hash || "#top")));
}
window.addEventListener("hashchange",highlight);
highlight();
