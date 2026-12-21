param([string]$fayl)
Add-Type -AssemblyName System.Drawing, System.Windows.Forms
$b = New-Object System.Drawing.Bitmap 1920,1080; $g=[System.Drawing.Graphics]::FromImage($b); $g.CopyFromScreen(0,0,0,0,$b.Size); $b.Save($fayl); 
