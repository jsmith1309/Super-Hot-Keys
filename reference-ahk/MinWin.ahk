#Requires AutoHotKey 2.0

;NumLock always enabled
SetNumlockState "AlwaysOn"

;Disable caps lock
SetCapsLockState "AlwaysOff"

;Disable Scroll Lock
SetScrollLockState "AlwaysOff"

;Minimize active window
;!Down::WinMinimize "A" ; Alt+Down

;Put Windows to Sleep - Win + Shift + F12
#+F12::
;Sleep/Suspend:
{
   DllCall("PowrProf\SetSuspendState", "int", 0, "int", 0, "int", 0)
   return
}

;Change Volume
#F5::
{
Send "{Volume_Down}" ; Win+F5
;SoundSetVolume "-10" ; Win+F5
return
}

#F6::
{
Send "{Volume_Up}" ; Win+F6
;SoundSetVolume "+10" ; Win+F6
return
}

;Insert Rupee character
!q::
{
SendInput "{₹}" ; Alt + Q
return
}

; Suspend AutoHotkey
#ScrollLock::Suspend ; Win + ScrollLock
return
