ENTRY(bootstrap)
SECTIONS {
  . = 0x1000;
  .text : { *(.text*) }
  . = ALIGN(0x1000);
  .rdata : { *(.rodata*) *(.rdata*) }
  . = ALIGN(0x1000);
  .data : { *(.data*) *(.bss*) *(COMMON) . = ALIGN(16); BYTE(0) }
  . = ALIGN(0x1000);
  .reloc : { *(.reloc*) }
  /DISCARD/ : { *(.eh_frame*) *(.comment*) *(.note*) }
}
