function submitSignup(allowSignup=true, pointer=false) {
  if (location.origin !== "https://www.roblox.com") return "wrongPage";
  const state=document.documentElement.dataset;
  const visible=e=>e.getClientRects().length && !e.closest("[hidden],[inert],[aria-hidden=true]") &&
    getComputedStyle(e).visibility!=="hidden";
  const disabled=e=>e.matches(":disabled") || e.getAttribute("aria-disabled")==="true";
  const clean=s=>s.replace(/[\s.。]/g,"");
  const terms=[
    "사용자 계약의 이용 약관을 검토했고 이에 동의하며 개인정보 처리방침을 인정합니다",
    "개인정보의 제삼자 제공에 동의합니다",
    "개인정보 국외 이전에 동의합니다",
    "필수 개인정보의 수집 및 처리에 동의합니다",
    "선택적 개인정보의 수집 및 처리에 동의합니다",
    "필수 및 선택적 약관을 포함한 모든 약관에 동의합니다"
  ].map(clean);
  const buttons=[...document.querySelectorAll("button,[role=button]")]
    .filter(e=>visible(e) && clean(e.innerText)==="동의");
  if (state.vxnqrAgreed) return "agreed";
  if (buttons.length || clean(document.body.innerText).includes("동의필요")) {
    if (buttons.length!==1) return "review";
    const [agree]=buttons;
    let root=agree.parentElement;
    while(root && !clean(root.innerText).includes("동의필요")) root=root.parentElement;
    if(!root || !terms.every(t=>clean(root.innerText).includes(t))) return "review";
    const selector="input[type=checkbox],[role=checkbox]";
    const boxes=[...root.querySelectorAll(selector)].filter(e=>!e.querySelector("input[type=checkbox]"));
    if(boxes.length!==6) return "review";
    const rows=new Map();
    for (const box of boxes) {
      let row=box.labels?.[0] || box;
      while(row && row!==root && !terms.includes(clean(row.innerText || ""))) row=row.parentElement;
      if (!row || row===root || !visible(row)) return "review";
      const index=terms.indexOf(clean(row.innerText));
      const checked=box.matches("input") ? (box.indeterminate ? "mixed" : String(box.checked)) : box.getAttribute("aria-checked");
      if(rows.has(index) || !["true","false","mixed"].includes(checked)) return "review";
      rows.set(index,{box,checked});
    }
    if(rows.get(4).checked!=="false" || rows.get(5).checked==="true") return "optional";
    for(let i=0;i<4;i++) {
      const {box,checked}=rows.get(i);
      if(checked==="true")continue;
      if(checked!=="false" || disabled(box) || state["vxnqrRequired"+i])return "review";
      state["vxnqrRequired"+i]="1";
      if(pointer)window.__signupTarget=box;else box.click();
      return "required";
    }
    if(disabled(agree))return "waiting";
    state.vxnqrAgreed="1";
    if(pointer)window.__signupTarget=agree;else agree.click();
    return "agreed";
  }
  if (!allowSignup || state.vxnqrSubmitted) return "duplicate";
  if (!/^\/(?:[a-z]{2}(?:-[a-z]{2})?\/)?createaccount\/?$/i.test(location.pathname)) return "wrongPage";
  if(document.querySelector('[aria-modal="true"]:not([hidden])'))return "blocked";
  const button=document.querySelector("button#signup-button");
  if (!button || !visible(button)) return "missing";
  if (disabled(button))return "disabled";
  if (["signup-username","signup-password","YearDropdown","MonthDropdown","DayDropdown"]
      .some(id=>!document.getElementById(id)?.value))return "incomplete";
  state.vxnqrSubmitted="1";
  if(pointer)window.__signupTarget=button;else button.click();
  return "clicked";
}