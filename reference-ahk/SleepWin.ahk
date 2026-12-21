;Put Windows to Sleep - Win + Shift + F12
#+F12::
;Sleep/Suspend:
{
   DllCall("PowrProf\SetSuspendState", "int", 0, "int", 0, "int", 0)
   return
} 
