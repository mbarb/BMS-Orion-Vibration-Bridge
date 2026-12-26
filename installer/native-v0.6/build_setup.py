#!/usr/bin/env python3
"""Build a native x64 test setup that compiles the bundled C# sources on Windows.

Requires x86-64 Linux, GCC/binutils and Python 3; no network or Windows toolchain.
For the public release prefer the normal Windows/Inno Setup workflow.
"""
from pathlib import Path
import base64, struct, subprocess, tempfile, shutil, sys

HERE=Path(__file__).resolve().parent
PROJECT=HERE.parent.parent
ICON=PROJECT/'assets/orion.ico'
OUT=Path(sys.argv[1]).resolve() if len(sys.argv)>1 else PROJECT/'dist/BMS-Orion-Vibration-Setup-v0.6.3-beta.exe'
def align(n,a):return (n+a-1)&~(a-1)
def pack(fmt,*args):return struct.pack('<'+fmt,*args)
def sh(*args,cwd=None):
    return subprocess.check_output(args,cwd=cwd)
def resources(rva):
    raw=ICON.read_bytes()
    reserved,typ,n=struct.unpack_from('<HHH',raw)
    assert (reserved,typ)==(0,1)
    images={}
    group=bytearray(pack('HHH',0,1,n))
    for i in range(n):
        w,h,c,r,planes,bits,length,offset=struct.unpack_from('<BBBBHHII',raw,6+16*i)
        assert offset+length<=len(raw)
        images[i+1]={1033:raw[offset:offset+length]}
        group+=pack('BBBBHHIH',w,h,c,r,planes,bits,length,i+1)
    manifest=b'<?xml version="1.0" encoding="UTF-8" standalone="yes"?><assembly xmlns="urn:schemas-microsoft-com:asm.v1" manifestVersion="1.0"><assemblyIdentity version="0.6.3.0" processorArchitecture="amd64" name="BMSOrionVibration.Setup" type="win32"/><trustInfo xmlns="urn:schemas-microsoft-com:asm.v3"><security><requestedPrivileges><requestedExecutionLevel level="asInvoker" uiAccess="false"/></requestedPrivileges></security></trustInfo></assembly>'
    tree={3:images,14:{1:{1033:bytes(group)}},24:{1:{1033:manifest}}}
    buf=bytearray()
    leaves=[]
    def allocate(n):
        off=len(buf);buf.extend(bytes(n));return off
    def directory(node):
        off=allocate(16+8*len(node))
        struct.pack_into('<IIHHHH',buf,off,0,0,0,0,0,len(node))
        for i,(ident,child) in enumerate(sorted(node.items())):
            if isinstance(child,dict): target=0x80000000|directory(child)
            else:
                target=allocate(16);leaves.append((target,child))
            struct.pack_into('<II',buf,off+16+i*8,ident,target)
        return off
    assert directory(tree)==0
    for entry,data in leaves:
        buf.extend(bytes(align(len(buf),4)-len(buf)))
        off=allocate(len(data));buf[off:off+len(data)]=data
        struct.pack_into('<IIII',buf,entry,rva+off,len(data),0,0)
    return bytes(buf)
def build():
    template=(HERE/'InstallerHelper.template.cs').read_text()
    for name in ('OrionBridge','HotasInput','HotasPanel'):
        template=template.replace('__'+name.upper()+'_BASE64__',base64.b64encode((PROJECT/'src'/ (name+'.cs')).read_bytes()).decode())
    template=template.replace('__ICON_BASE64__',base64.b64encode(ICON.read_bytes()).decode())
    assert '_BASE64__' not in template
    with tempfile.TemporaryDirectory() as temp:
        t=Path(temp)
        for f in ('bootstrap.c','imports.S','link.ld'):shutil.copyfile(HERE/f,t/f)
        (t/'InstallerHelper.cs').write_text(template,encoding='utf-8')
        sh('gcc','-c','-O2','-mabi=ms','-fshort-wchar','-ffreestanding','-fpie','-fno-stack-protector','-fno-asynchronous-unwind-tables','-fno-unwind-tables','-fno-ident','-mno-red-zone','-fvisibility=hidden','bootstrap.c','-o','bootstrap.o',cwd=t)
        sh('as','--64','imports.S','-o','imports.o',cwd=t)
        sh('ld','-T','link.ld','-o','bootstrap.elf','bootstrap.o','imports.o',cwd=t)
        syms={}
        for line in sh('nm','-n','bootstrap.elf',cwd=t).decode().splitlines():
            fields=line.split()
            if len(fields)==3: syms[fields[2]]=int(fields[0],16)
        # Read ELF section RVAs/bytes using ordinary ELF64 section headers.
        elf=(t/'bootstrap.elf').read_bytes()
        assert elf[:6]==b'\x7fELF\x02\x01'
        shoff=struct.unpack_from('<Q',elf,40)[0]
        shentsize,shnum,shstrndx=struct.unpack_from('<HHH',elf,58)
        headers=[struct.unpack_from('<IIQQQQIIQQ',elf,shoff+i*shentsize) for i in range(shnum)]
        h=headers[shstrndx];names=elf[h[4]:h[4]+h[5]]
        byname={}
        for h in headers:
            name=names[h[0]:].split(b'\0',1)[0].decode()
            byname[name]=(h[3],elf[h[4]:h[4]+h[5]])
        defs=[('.text',0x60000020),('.rdata',0x40000040),('.data',0xC0000040),('.reloc',0x42000040)]
        sections=[(name,byname[name][0],byname[name][1],flags) for name,flags in defs]
        rsrc_rva=align(sections[-1][1]+len(sections[-1][2]),0x1000)
        sections.append(('.rsrc',rsrc_rva,resources(rsrc_rva),0x40000040))
        image_size=align(sections[-1][1]+len(sections[-1][2]),0x1000)
        size_headers=align(0x80+4+20+240+40*len(sections),0x200)
        # PE32+ optional header. The linked code is RIP-relative, all import
        # table addresses are RVAs, and relocation table has no absolute fixups.
        opt=bytearray(240)
        code_size=align(len(sections[0][2]),0x200)
        data_size=sum(align(len(s[2]),0x200) for s in sections[1:])
        struct.pack_into('<HBBIIIIIQIIHHHHHHIIIIHHQQQQII',opt,0,
            0x20b,14,0,code_size,data_size,0,syms['bootstrap'],sections[0][1],0x140000000,
            0x1000,0x200,6,0,0,6,6,0,0,image_size,size_headers,0,2,0x8160,
            0x100000,0x1000,0x100000,0x1000,0,16)
        for entry,address,size in [
            (1,syms['import_start'],syms['import_end']-syms['import_start']),
            (2,rsrc_rva,len(sections[-1][2])),
            (5,byname['.reloc'][0],len(byname['.reloc'][1])),
            (12,syms['iat_start'],syms['iat_end']-syms['iat_start'])]:
            struct.pack_into('<II',opt,112+8*entry,address,size)
        dos=bytearray(0x80);dos[:2]=b'MZ';struct.pack_into('<I',dos,0x3c,0x80)
        header=dos+b'PE\0\0'+pack('HHIIIHH',0x8664,len(sections),0,0,0,240,0x22)+opt
        offset=size_headers;data=bytearray()
        for name,rva,body,flags in sections:
            raw_size=align(len(body),0x200)
            header+=pack('8sIIIIIIHHI',name.encode(),len(body),rva,raw_size,offset,0,0,0,0,flags)
            data+=body+bytes(raw_size-len(body));offset+=raw_size
        assert len(header)<=size_headers
        result=header+bytes(size_headers-len(header))+data
        assert template.encode() in result
        assert base64.b64encode(ICON.read_bytes()) in result
        OUT.parent.mkdir(parents=True,exist_ok=True)
        OUT.write_bytes(result)
        print(f'{OUT}: {len(result)} bytes; {len(sections)} PE sections')
if __name__=='__main__':
    # Kept for reference: it builds the separate ViperAce Test product from three sources.
    sys.exit('Retired after v0.6.3. Use installer/Setup.iss, or run this script from the v0.6.3 tag.')
