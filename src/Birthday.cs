using System.Globalization;
using System.Security.Cryptography;
using System.Text;

internal partial class Signup {
    static bool ValidDate(string value) =>
        DateTime.TryParseExact(value,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var date)
        && date <= DateTime.Today;

    void LoadDate() {
        if(!File.Exists(dateFile))return;
        var bytes=ProtectedData.Unprotect(File.ReadAllBytes(dateFile),null,DataProtectionScope.CurrentUser);
        var value=Encoding.UTF8.GetString(bytes);
        if(!ValidDate(value))throw new InvalidDataException("저장된 날짜를 확인하세요.");
        birthday.Text=value;
    }

    bool SaveDate() {
        if(!ValidDate(birthday.Text)){
            status.Text="실제 생년월일을 YYYY-MM-DD 형식으로 입력하세요. 미래 날짜는 사용할 수 없습니다.";
            return false;
        }
        try {
            Directory.CreateDirectory(Path.GetDirectoryName(dateFile));
            var data=ProtectedData.Protect(Encoding.UTF8.GetBytes(birthday.Text),null,DataProtectionScope.CurrentUser);
            var temp=dateFile+Guid.NewGuid().ToString("N")+".tmp";
            try {
                File.WriteAllBytes(temp,data);
                File.Move(temp,dateFile,true);
            } finally { File.Delete(temp); }
            return true;
        } catch(Exception ex) {
            status.Text="날짜 저장 실패\n"+ex.Message;
            return false;
        }
    }
}