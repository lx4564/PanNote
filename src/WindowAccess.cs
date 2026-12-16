using System;
using System.Runtime.InteropServices;

namespace PanNote
{
    // Only read the UAC elevation flag. Access may be unavailable for protected applications.
    internal static class WindowAccess
    {
        [DllImport("kernel32.dll",SetLastError=true)]
        static extern IntPtr OpenProcess(uint access,bool inherit,uint pid);
        [DllImport("advapi32.dll",SetLastError=true)]
        static extern bool OpenProcessToken(IntPtr process,uint access,out IntPtr token);
        [DllImport("advapi32.dll",SetLastError=true)]
        static extern bool GetTokenInformation(IntPtr token,int infoClass,out int value,int size,out int returned);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);

        public static bool? Elevated(uint pid) {
            const uint QueryLimited=0x1000, QueryFlag=8;
            const int Elevation=20;
            IntPtr process=OpenProcess(QueryLimited,false,pid);
            if(process==IntPtr.Zero) return null;
            try {
                IntPtr token;
                if(!OpenProcessToken(process,QueryFlag,out token)) return null;
                try {
                    int value,size;
                    if(!GetTokenInformation(token,Elevation,out value,sizeof(int),out size)) return null;
                    return value!=0;
                } finally {CloseHandle(token);}
            } finally {CloseHandle(process);}
        }
        public static string Label(uint pid) {
            var flag=Elevated(pid);
            return !flag.HasValue?"权限未知":flag.Value?"管理员":"普通";
        }
    }
}
