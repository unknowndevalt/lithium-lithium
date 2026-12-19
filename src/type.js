function typeChar(id, prefix, char, last) {
  if(location.origin!=="https://www.roblox.com" ||
     !/^\/(?:[a-z]{2}(?:-[a-z]{2})?\/)?createaccount\/?$/i.test(location.pathname))return "page";
  const expected=id==="signup-password" ? "password" : "text";
  const next=prefix+char;
  const get=()=>document.getElementById(id);
  const available=e=>e && e.type===expected && !e.disabled && !e.readOnly && e.getClientRects().length;
  let input=get();
  if(!available(input))return "wait";
  if(input.value!==prefix && input.value!==next)return "changed";
  if(input.value!==next){
    if(document.activeElement!==input)input.focus();
    if(input!==get() || !available(input))return "wait";
    if(input.value!==prefix)return "changed";
    if(input.maxLength>=0 && next.length>input.maxLength)return "limit";
    const set=Object.getOwnPropertyDescriptor(HTMLInputElement.prototype,"value").set;
    set.call(input,next);
    input.dispatchEvent(new InputEvent("input",{bubbles:true,data:char,inputType:"insertText"}));
  }
  input=get();
  if(!available(input))return "wait";
  if(input.value!==next)return input.value===prefix ? "wait" : "changed";
  if(last){
    input.dispatchEvent(new Event("change",{bubbles:true}));
    input.blur();
  }
  return "ok";
}