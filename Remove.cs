// SPDX-License-Identifier: MIT
using System;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;
class RemoveAstra {
    [STAThread] static void Main(){
        try{
            Process.Start(Path.Combine(Environment.SystemDirectory,"msiexec.exe"),"/x {A37B59E3-6C7A-47A4-8A93-028C15DB7CAB} /norestart");
        }catch(Exception ex){MessageBox.Show(ex.Message,"آسترا استودیو");}
    }
}
