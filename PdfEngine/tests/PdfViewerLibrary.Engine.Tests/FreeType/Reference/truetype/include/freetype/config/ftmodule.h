/* Only the TrueType driver (and the sfnt module it needs): FT_LOAD_DEFAULT then means native bytecode hinting. */
FT_USE_MODULE( FT_Driver_ClassRec, tt_driver_class )
FT_USE_MODULE( FT_Module_Class, sfnt_module_class )
