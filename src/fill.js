function fillSignup(username, password, birthday, pointer=false) {
  if (location.origin !== "https://www.roblox.com" ||
      !/^\/(?:[a-z]{2}(?:-[a-z]{2})?\/)?createaccount\/?$/i.test(location.pathname))
    return "공식 가입 화면을 열어 주세요.";
  const user = document.querySelector("input#signup-username");
  const pass = document.querySelector("input#signup-password");
  if (!user || !pass || user.type !== "text" || pass.type !== "password" ||
      user.form !== pass.form ||
      [user, pass].some(el => el.disabled || el.readOnly || !el.getClientRects().length))
    return "가입 입력란을 찾지 못했습니다. 로딩과 생년월일 입력 후 다시 시도하세요.";
  if (user.value || pass.value) return "기존 값이 있습니다. 두 칸을 직접 비운 뒤 다시 시도하세요.";
  let dates = [];
  if (birthday) {
    const [year, month, day] = birthday.split("-");
    const months = "Jan Feb Mar Apr May Jun Jul Aug Sep Oct Nov Dec".split(" ");
    dates = [["Year", year], ["Month", months[Number(month)-1]], ["Day", day]]
      .map(([part, value]) => [document.getElementById(part+"Dropdown"), value]);
    for (const [field, value] of dates) {
      if (!(field instanceof HTMLSelectElement) || field.disabled || !field.getClientRects().length ||
          !Array.from(field.options).some(o=>!o.disabled && o.value===value))
        return "가입 화면에서 선택할 수 없는 날짜입니다. 생년월일을 확인하세요.";
      if (field.value && field.value!==value)
        return "화면의 날짜가 다릅니다. 날짜를 비우거나 다시 확인하세요.";
    }
    for (const [field, value] of dates) {
      if (field.value===value) continue;
      if(pointer){
        window.__signupTarget=field;
        window.__signupValue=value;
        return "date";
      }
      Object.getOwnPropertyDescriptor(HTMLSelectElement.prototype, "value").set.call(field,value);
      field.dispatchEvent(new Event("input",{bubbles:true}));
      field.dispatchEvent(new Event("change",{bubbles:true}));
      return "date";
    }
    if (dates.some(([field,value])=>!field.isConnected || field.value!==value))
      return "생년월일이 적용되지 않았습니다. 화면을 확인하세요.";
  }
  return "typing";
}
