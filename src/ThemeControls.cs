using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
namespace MouseStudioV2
{
    sealed class HeaderPanel : Panel
    {
        public HeaderPanel(){DoubleBuffered=true;}
        protected override void OnPaintBackground(PaintEventArgs e){using(LinearGradientBrush b=new LinearGradientBrush(ClientRectangle,Color.FromArgb(28,25,46),Palette.Bg,0f))e.Graphics.FillRectangle(b,ClientRectangle);using(Pen p=new Pen(Palette.Line))e.Graphics.DrawLine(p,0,Height-1,Width,Height-1);}
    }
    sealed class DarkComboBox : ComboBox
    {
        public DarkComboBox(){DrawMode=DrawMode.OwnerDrawFixed;DropDownStyle=ComboBoxStyle.DropDownList;BackColor=Palette.Card;ForeColor=Palette.Text;FlatStyle=FlatStyle.Flat;ItemHeight=28;}
        protected override void OnDrawItem(DrawItemEventArgs e){if(e.Index<0)return;bool selected=(e.State&DrawItemState.Selected)!=0;using(SolidBrush b=new SolidBrush(selected?Color.FromArgb(63,51,98):Palette.Card))e.Graphics.FillRectangle(b,e.Bounds);Rectangle text=e.Bounds;text.Inflate(-10,0);TextRenderer.DrawText(e.Graphics,Items[e.Index].ToString(),Font,text,Palette.Text,TextFormatFlags.Left|TextFormatFlags.VerticalCenter);if((e.State&DrawItemState.Focus)!=0)e.DrawFocusRectangle();}
    }
    sealed class StatusBadge : Control
    {
        public bool Applied,Pending;
        public StatusBadge(){DoubleBuffered=true;Size=new Size(144,30);}
        protected override void OnPaint(PaintEventArgs e){Graphics g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.Clear(BackColor);Color c=Pending?Color.FromArgb(255,208,121):Applied?Color.FromArgb(112,226,193):Palette.Muted;using(GraphicsPath p=Palette.Round(new RectangleF(0,0,Width-1,Height-1),14))using(SolidBrush b=new SolidBrush(Color.FromArgb(31,38,52)))g.FillPath(b,p);using(SolidBrush b=new SolidBrush(c))g.FillEllipse(b,13,11,7,7);TextRenderer.DrawText(g,Text,Font,new Rectangle(27,0,Width-30,Height),c,TextFormatFlags.Left|TextFormatFlags.VerticalCenter);}
    }
}
