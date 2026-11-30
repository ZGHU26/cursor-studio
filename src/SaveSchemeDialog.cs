using System;
using System.Drawing;
using System.Windows.Forms;
namespace MouseStudioV2
{
    sealed class SaveSchemeDialog : Form
    {
        readonly TextBox name=new TextBox();
        public string SchemeName{get{return name.Text.Trim();}}
        public SaveSchemeDialog(StudioSettings settings)
        {
            AutoScaleMode=AutoScaleMode.None;Text="保存这套搭配？";ClientSize=new Size(556,324);BackColor=Palette.Bg;ForeColor=Palette.Text;Font=new Font("Microsoft YaHei UI",14,FontStyle.Regular,GraphicsUnit.Pixel);StartPosition=FormStartPosition.CenterParent;FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;MinimizeBox=false;ShowInTaskbar=false;
            Controls.Add(new Label{Text="把这次修改，留作下次使用。",Bounds=new Rectangle(24,20,508,36),Font=new Font(Font.FontFamily,23,FontStyle.Regular,GraphicsUnit.Pixel)});
            Controls.Add(new Label{Text="保存后会显示在「我的方案」中。",ForeColor=Palette.Muted,Bounds=new Rectangle(26,64,505,28)});
            Controls.Add(new Label{Text=Artwork.Name(settings.Style)+"  ·  "+settings.Size+" px  ·  #"+(settings.Accent&0xffffff).ToString("X6"),ForeColor=Color.FromArgb(settings.Accent),Bounds=new Rectangle(26,103,505,28)});
            name.Text=Artwork.Name(settings.Style)+" "+DateTime.Now.ToString("MMdd-HHmmss");name.Bounds=new Rectangle(26,145,504,32);name.BackColor=Palette.Card;name.ForeColor=Palette.Text;name.BorderStyle=BorderStyle.FixedSingle;name.AccessibleName="方案名称";Controls.Add(name);
            Button save=Add("保存到我的方案",26,203,238,true,DialogResult.OK);Add("仅记住当前设置",280,203,250,false,DialogResult.No);Button cancel=Add("取消",410,270,120,false,DialogResult.Cancel);AcceptButton=save;CancelButton=cancel;
            DpiSupport.ScaleForm(this);Shown+=delegate{name.Focus();name.SelectAll();};
        }
        Button Add(string text,int x,int y,int width,bool primary,DialogResult result){SoftButton b=new SoftButton{Text=text,Bounds=new Rectangle(x,y,width,42),Primary=primary,Font=Font,DialogResult=result};Controls.Add(b);return b;}
    }
}

