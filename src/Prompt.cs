using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Xingyu {
    static class Prompt {
        public static bool Confirm(Window parent,string title,string note,string details,string verb,bool risk){
            var dialog=new Window{
                WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,AllowsTransparency=true,
                Background=Brushes.Transparent,SizeToContent=SizeToContent.WidthAndHeight,
                WindowStartupLocation=parent==null?WindowStartupLocation.CenterScreen:WindowStartupLocation.CenterOwner,
                Title=title,ShowInTaskbar=parent==null,Icon=Icons.Logo,FontFamily=UI.Han
            };
            if(parent!=null)dialog.Owner=parent;
            var badge=UI.Box(UI.Glyph(risk?UI.Delete:UI.Info,20,risk?(UI.IsLightPalette?"#AF2541":"#FFA8AA"):UI.Blue),risk?"#19F24671":"#195277D8",13,12);
            var heading=UI.Row(badge,UI.Margin(UI.T(title,19.5,UI.White,true),14));
            var explanation=UI.T(note,14,UI.Ink);explanation.TextWrapping=TextWrapping.Wrap;
            var desc=UI.T(details,12.5,UI.Soft);desc.TextWrapping=TextWrapping.Wrap;
            var info=UI.Box(desc,"#263858",12,13);
            var cancel=UI.LabelBtn(null,"取消",delegate{dialog.DialogResult=false;});cancel.IsCancel=true;
            var accept=UI.LabelBtn(null,verb,delegate{dialog.DialogResult=true;},true);
            if(risk){accept.Background=UI.Paint(UI.Parse("#BD284A"));accept.BorderBrush=UI.Paint(UI.Parse("#93F59AB4"));}
            var row=UI.End(UI.Row(cancel,UI.Margin(accept,10)));
            var scroll=UI.Scroll(UI.Col(explanation,UI.Margin(info,0,13,0,2)));scroll.MaxHeight=Math.Min(350,SystemParameters.WorkArea.Height*.5);
            var layout=UI.Col(heading,UI.Margin(scroll,0,16,0,20),row);layout.Width=394;
            var card=UI.Box(layout,"#1A2943",21,24,"#304260");
            var wrapper=UI.Layers(new Frost(false,21),card);wrapper.Margin=new Thickness(18);
            wrapper.Effect=UI.Shadow(18,4,.25);
            dialog.Content=wrapper;
            dialog.Loaded+=delegate{cancel.Focus();Keyboard.Focus(cancel);Motion.Entrance(wrapper,14,0,224,.955);};
            return dialog.ShowDialog()==true;
        }
    }
}
