.section .rdata,"a"
.balign 8
.global import_start,import_end
import_start:
.long ilt0,0,0,dll0,iat0
.long ilt1,0,0,dll1,iat1
.long 0,0,0,0,0
import_end:
.balign 8
ilt0:
.quad hn_GetTempPathW
.quad hn_GetTempFileNameW
.quad hn_DeleteFileW
.quad hn_CreateDirectoryW
.quad hn_RemoveDirectoryW
.quad hn_CreateFileW
.quad hn_WriteFile
.quad hn_CloseHandle
.quad hn_GetEnvironmentVariableW
.quad hn_GetFileAttributesW
.quad hn_CreateProcessW
.quad hn_WaitForSingleObject
.quad hn_GetExitCodeProcess
.quad hn_ExitProcess
.quad 0
dll0:
.asciz "KERNEL32.dll"
.balign 2
hn_GetTempPathW:
.short 0
.asciz "GetTempPathW"
.balign 2
hn_GetTempFileNameW:
.short 0
.asciz "GetTempFileNameW"
.balign 2
hn_DeleteFileW:
.short 0
.asciz "DeleteFileW"
.balign 2
hn_CreateDirectoryW:
.short 0
.asciz "CreateDirectoryW"
.balign 2
hn_RemoveDirectoryW:
.short 0
.asciz "RemoveDirectoryW"
.balign 2
hn_CreateFileW:
.short 0
.asciz "CreateFileW"
.balign 2
hn_WriteFile:
.short 0
.asciz "WriteFile"
.balign 2
hn_CloseHandle:
.short 0
.asciz "CloseHandle"
.balign 2
hn_GetEnvironmentVariableW:
.short 0
.asciz "GetEnvironmentVariableW"
.balign 2
hn_GetFileAttributesW:
.short 0
.asciz "GetFileAttributesW"
.balign 2
hn_CreateProcessW:
.short 0
.asciz "CreateProcessW"
.balign 2
hn_WaitForSingleObject:
.short 0
.asciz "WaitForSingleObject"
.balign 2
hn_GetExitCodeProcess:
.short 0
.asciz "GetExitCodeProcess"
.balign 2
hn_ExitProcess:
.short 0
.asciz "ExitProcess"
.balign 8
ilt1:
.quad hn_MessageBoxW
.quad 0
dll1:
.asciz "USER32.dll"
.balign 2
hn_MessageBoxW:
.short 0
.asciz "MessageBoxW"
.balign 16
.global payload_begin,payload_end
payload_begin:
.incbin "InstallerHelper.cs"
payload_end:
.section .data,"aw"
.balign 8
.global iat_start,iat_end
iat_start:
iat0:
.global iat_GetTempPathW
.hidden iat_GetTempPathW
iat_GetTempPathW:
.quad hn_GetTempPathW
.global iat_GetTempFileNameW
.hidden iat_GetTempFileNameW
iat_GetTempFileNameW:
.quad hn_GetTempFileNameW
.global iat_DeleteFileW
.hidden iat_DeleteFileW
iat_DeleteFileW:
.quad hn_DeleteFileW
.global iat_CreateDirectoryW
.hidden iat_CreateDirectoryW
iat_CreateDirectoryW:
.quad hn_CreateDirectoryW
.global iat_RemoveDirectoryW
.hidden iat_RemoveDirectoryW
iat_RemoveDirectoryW:
.quad hn_RemoveDirectoryW
.global iat_CreateFileW
.hidden iat_CreateFileW
iat_CreateFileW:
.quad hn_CreateFileW
.global iat_WriteFile
.hidden iat_WriteFile
iat_WriteFile:
.quad hn_WriteFile
.global iat_CloseHandle
.hidden iat_CloseHandle
iat_CloseHandle:
.quad hn_CloseHandle
.global iat_GetEnvironmentVariableW
.hidden iat_GetEnvironmentVariableW
iat_GetEnvironmentVariableW:
.quad hn_GetEnvironmentVariableW
.global iat_GetFileAttributesW
.hidden iat_GetFileAttributesW
iat_GetFileAttributesW:
.quad hn_GetFileAttributesW
.global iat_CreateProcessW
.hidden iat_CreateProcessW
iat_CreateProcessW:
.quad hn_CreateProcessW
.global iat_WaitForSingleObject
.hidden iat_WaitForSingleObject
iat_WaitForSingleObject:
.quad hn_WaitForSingleObject
.global iat_GetExitCodeProcess
.hidden iat_GetExitCodeProcess
iat_GetExitCodeProcess:
.quad hn_GetExitCodeProcess
.global iat_ExitProcess
.hidden iat_ExitProcess
iat_ExitProcess:
.quad hn_ExitProcess
.quad 0
iat1:
.global iat_MessageBoxW
.hidden iat_MessageBoxW
iat_MessageBoxW:
.quad hn_MessageBoxW
.quad 0
iat_end:
.section .reloc,"a"
.long 0x1000,12
.short 0,0
.section .note.GNU-stack,"",@progbits
