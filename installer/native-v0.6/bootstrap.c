#include <stddef.h>
#include <stdint.h>
typedef uint32_t DWORD;
typedef int32_t BOOL;
typedef uint16_t WORD;
typedef void *HANDLE;
typedef wchar_t W;
#define HIDDEN __attribute__((visibility("hidden")))
#define API(name) ((Fn##name)iat_##name)
#define IMPORT(name,rettype,...) typedef rettype (*Fn##name)(__VA_ARGS__); extern void *iat_##name HIDDEN
#define VALID_HANDLE(h) ((h)!=((HANDLE)(intptr_t)-1) && (h)!=0)
typedef struct {
    DWORD cb; W *reserved,*desktop,*title; DWORD x,y,xSize,ySize,xChars,yChars,fill,flags;
    WORD show,cbReserved2; unsigned char *reserved2; HANDLE in,out,err;
} STARTUP;
typedef struct { HANDLE process,thread; DWORD processId,threadId; } PROCINFO;
_Static_assert(sizeof(STARTUP)==104,"STARTUPINFOW");
_Static_assert(sizeof(PROCINFO)==24,"PROCESS_INFORMATION");
IMPORT(GetTempPathW,DWORD,DWORD,W*);
IMPORT(GetTempFileNameW,DWORD,const W*,const W*,DWORD,W*);
IMPORT(DeleteFileW,BOOL,const W*);
IMPORT(CreateDirectoryW,BOOL,const W*,void*);
IMPORT(RemoveDirectoryW,BOOL,const W*);
IMPORT(CreateFileW,HANDLE,const W*,DWORD,DWORD,void*,DWORD,DWORD,HANDLE);
IMPORT(WriteFile,BOOL,HANDLE,const void*,DWORD,DWORD*,void*);
IMPORT(CloseHandle,BOOL,HANDLE);
IMPORT(GetEnvironmentVariableW,DWORD,const W*,W*,DWORD);
IMPORT(GetFileAttributesW,DWORD,const W*);
IMPORT(CreateProcessW,BOOL,const W*,W*,void*,void*,BOOL,DWORD,void*,const W*,STARTUP*,PROCINFO*);
IMPORT(WaitForSingleObject,DWORD,HANDLE,DWORD);
IMPORT(GetExitCodeProcess,BOOL,HANDLE,DWORD*);
IMPORT(ExitProcess,void,DWORD);
IMPORT(MessageBoxW,int,void*,const W*,const W*,unsigned);
extern const unsigned char payload_begin[] HIDDEN;
extern const unsigned char payload_end[] HIDDEN;
static W temp[1024],dir[1024],src[1024],exe[1024],win[1024],compiler[1024],command[8192];
static STARTUP si;
static PROCINFO pi;
static DWORD written,exitcode;
static W* append(W* d,const W* s){while(*s){*d++=*s++;}*d=0;return d;}
static W* quoted(W* d,const W* s){*d++=L'"';d=append(d,s);*d++=L'"';*d=0;return d;}
static void concat(W*d,const W*a,const W*b){append(append(d,a),b);}
static void display(const W*s){API(MessageBoxW)(0,s,L"BMS Orion Vibration Setup",0x10);}
static void cleanup(void){if(src[0])API(DeleteFileW)(src);if(exe[0])API(DeleteFileW)(exe);if(dir[0])API(RemoveDirectoryW)(dir);}
static void fail(const W*error){display(error);cleanup();API(ExitProcess)(1);}
static BOOL run(const W*application,W*args,DWORD flags,DWORD*result){
    si.cb=sizeof(si);
    if(!API(CreateProcessW)(application,args,0,0,0,flags,0,0,&si,&pi))return 0;
    API(WaitForSingleObject)(pi.process,0xffffffffu);
    BOOL ok=API(GetExitCodeProcess)(pi.process,result);
    API(CloseHandle)(pi.thread);API(CloseHandle)(pi.process);
    return ok;
}
void bootstrap(void) HIDDEN;
void bootstrap(void){
    DWORD n=API(GetTempPathW)(1024,temp);
    if(!n||n>=1000){display(L"Unable to locate the Windows temporary folder.");API(ExitProcess)(1);return;}
    if(!API(GetTempFileNameW)(temp,L"OBM",0,dir)){display(L"Unable to create the setup temporary folder.");API(ExitProcess)(1);return;}
    if(!API(DeleteFileW)(dir)||!API(CreateDirectoryW)(dir,0)){display(L"Unable to create the setup temporary folder.");API(ExitProcess)(1);return;}
    concat(src,dir,L"\\SetupHelper.cs");concat(exe,dir,L"\\SetupHelper.exe");
    HANDLE h=API(CreateFileW)(src,0x40000000u,0,0,1,128,0);
    if(!VALID_HANDLE(h)){fail(L"Unable to write the local setup helper.");return;}
    DWORD length=(DWORD)(payload_end-payload_begin);
    BOOL ok=API(WriteFile)(h,payload_begin,length,&written,0);API(CloseHandle)(h);
    if(!ok||written!=length){fail(L"Unable to write the complete local setup helper.");return;}
    n=API(GetEnvironmentVariableW)(L"WINDIR",win,1024);
    if(!n||n>=900){fail(L"Unable to locate Windows.");return;}
    concat(compiler,win,L"\\Microsoft.NET\\Framework64\\v4.0.30319\\csc.exe");
    if(API(GetFileAttributesW)(compiler)==0xffffffffu)concat(compiler,win,L"\\Microsoft.NET\\Framework\\v4.0.30319\\csc.exe");
    if(API(GetFileAttributesW)(compiler)==0xffffffffu){fail(L"The built-in .NET Framework C# compiler is not available on this PC.");return;}
    W*p=quoted(command,compiler);
    p=append(p,L" /nologo /target:winexe /platform:anycpu /reference:System.dll /reference:System.Core.dll /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /out:");
    p=quoted(p,exe);p=append(p,L" ");quoted(p,src);
    if(!run(compiler,command,0x08000000u,&exitcode)||exitcode!=0){fail(L"Setup could not compile its local installer helper. Please contact support.");return;}
    quoted(command,exe);
    if(!run(exe,command,0,&exitcode)){fail(L"Setup could not launch its installer helper.");return;}
    cleanup();API(ExitProcess)(exitcode);
}
