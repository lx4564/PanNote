using System;
using System.Drawing;
using System.Collections.Generic;
using System.Windows.Forms;

namespace PanNote
{
    internal sealed class Calibration:Form
    {
        readonly List<Point> pads=new List<Point>();
        readonly string keys;
        public Point[] Result {get{return pads.ToArray();}}
        int editing=-1;
        public Calibration(Rectangle area,string mapping,Point[] saved=null) {
            keys=mapping;
            if(saved!=null && saved.Length==9)pads.AddRange(saved);
            AutoScaleMode=AutoScaleMode.None; FormBorderStyle=FormBorderStyle.None;
            StartPosition=FormStartPosition.Manual; Bounds=area; TopMost=true; ShowInTaskbar=false;
            BackColor=Color.FromArgb(4,22,34); Opacity=.58; DoubleBuffered=true;
            Cursor=Cursors.Cross; KeyPreview=true; Text="PanNote · 音区校准";
        }
        protected override void OnShown(EventArgs e) { base.OnShown(e); Activate(); }
        protected override void OnKeyDown(KeyEventArgs e) {
            base.OnKeyDown(e);
            if(e.KeyCode==Keys.Escape || e.KeyCode==Keys.F9) DialogResult=DialogResult.Cancel;
            if(e.KeyCode==Keys.Back) Undo();
            if(e.KeyCode==Keys.Enter && pads.Count==9 && editing<0) DialogResult=DialogResult.OK;
        }
        void Undo() {
            if(editing>=0)editing=-1;
            else if(pads.Count>0)pads.RemoveAt(pads.Count-1);
            Invalidate();
        }
        Rectangle Confirm {get{return new Rectangle(Width/2-165,20,190,54);}}
        Rectangle ResetArea {get{return new Rectangle(Width/2+40,20,125,54);}}
        protected override void OnMouseClick(MouseEventArgs e) {
            base.OnMouseClick(e);
            if(e.Button==MouseButtons.Right) {Undo();return;}
            if(e.Button!=MouseButtons.Left) return;
            if(pads.Count==9 && editing<0) {
                if(Confirm.Contains(e.Location)) {DialogResult=DialogResult.OK;return;}
                if(ResetArea.Contains(e.Location)){pads.Clear();Invalidate();return;}
                editing=pads.FindIndex(p=>Math.Abs(p.X-e.X)<=22 && Math.Abs(p.Y-e.Y)<=22);
                Invalidate();
                return;
            }
            if(e.X<4 || e.Y<4 || e.X>=Width-4 || e.Y>=Height-4) return;
            for(int i=0;i<pads.Count;i++)
                if(i!=editing && Math.Abs(pads[i].X-e.X)<12 && Math.Abs(pads[i].Y-e.Y)<12)return;
            if(editing>=0){pads[editing]=e.Location;editing=-1;} else pads.Add(e.Location);
            Invalidate();
        }
        protected override void OnPaint(PaintEventArgs e) {
            base.OnPaint(e);
            var g=e.Graphics; g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using(var f=Style.Face(15,true))
            using(var small=Style.Face(11,true))
            using(var align=new StringFormat {Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center}) {
                if(editing>=0)
                    g.DrawString("点击 "+keys[editing]+" 的新位置，右键取消调整",f,Brushes.Yellow,Width/2,45,align);
                else if(pads.Count<9)
                    g.DrawString("点击  "+keys[pads.Count]+"  音区中心    ·    "+(pads.Count+1)+" / 9",f,Brushes.Yellow,Width/2,45,align);
                else {
                    g.FillRectangle(Brushes.Aquamarine,Confirm);
                    g.DrawString("确认  Enter",f,Brushes.Black,Confirm,align);
                    g.FillRectangle(Brushes.White,ResetArea);
                    g.DrawString("重新定位",small,Brushes.Black,ResetArea,align);
                }
                g.DrawString(pads.Count==9?"请核对九个音区，点击标记可微调   ·   Esc 取消":"右键撤销上一个    ·    Esc 取消校准",small,Brushes.White,Width/2,98,align);
                for(int k=0;k<pads.Count;k++) {
                    var p=pads[k];
                    g.FillEllipse(k==editing?Brushes.Yellow:Brushes.Aquamarine,p.X-19,p.Y-19,38,38);
                    g.DrawString(keys[k].ToString(),small,Brushes.Black,p.X,p.Y,align);
                }
            }
        }
    }
}
