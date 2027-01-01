import re
S='Assets/_Project/Scripts/'
def ed(p,*subs):
    b=open(S+p,encoding='utf-8-sig',newline='').read(); crlf='\r\n' in b; bom=open(S+p,'rb').read(3)==b'\xef\xbb\xbf'
    t=b.replace('\r\n','\n')
    for a,c in subs:
        assert t.count(a)==1,(p,t.count(a),a); t=t.replace(a,c)
    if crlf:t=t.replace('\n','\r\n')
    open(S+p,'w',encoding='utf-8-sig' if bom else 'utf-8',newline='').write(t)
U='Game/UI/Widget/'
ed(U+'UiButton.cs',
("/// <summary>What a button is for; each one has its own colour in the kit.</summary>","/// <summary>What a button is for; each one has its own colour in the kit, and some a shape of their own.</summary>"),
("/// <summary>Mauve: everyday buttons.</summary>","/// <summary>Light with dark text: everyday buttons.</summary>"),
("/// <summary>Red: remove, sell, cancel.</summary>","/// <summary>Red with cut corners, like a stop sign: remove, sell, retire, cancel.</summary>"),
("/// <summary>Blue: opens another place (research, a panel, a tab).</summary>","/// <summary>Blue and pointed like a signpost: opens another place (research, a window).</summary>"),
("with the word.</summary>\n        View\n","with the word.</summary>\n        View,\n        /// <summary>Flat like the tab of a folder: a page of the window. The open one (SetChosen) is light.</summary>\n        Tab,\n        /// <summary>Round ends: one of a few choices, or a switch. What is on (SetChosen) is green.</summary>\n        Choice\n"),
("        [SerializeField] private Sprite offSprite;\n","        [Tooltip(\"Pressed = the open tab.\")]\n        [SerializeField] private UiStates tab;\n        [Tooltip(\"Pressed = switched on.\")]\n        [SerializeField] private UiStates choice;\n        [Tooltip(\"The everyday look is light, so its label is dark.\")]\n        [SerializeField] private bool lightSecondary;\n        [SerializeField] private Sprite offSprite;\n"),
("[Tooltip(\"On the yellow buy look.\")]","[Tooltip(\"On the light looks: yellow, everyday and the open tab.\")]"),
("[Tooltip(\"Font of the label on the yellow buy look.\")]","[Tooltip(\"Font of the label on the light looks.\")]"),
("        private bool buying;\n","        private UiButtonStyle lookStyle;\n"),
("        public void ConfigureView(","        /// <summary>The looks with a shape of their own. <paramref name=\"everyday\"/> is the light one.</summary>\n        public void ConfigureRoles(UiStates everyday, UiStates open, UiStates page, UiStates pick)\n        {\n            secondary = everyday; accent = open; tab = page; choice = pick; lightSecondary = true;\n        }\n\n        public void ConfigureView("),
("            buying = style == UiButtonStyle.Buy && buy.IsSet;\n","            lookStyle = style;\n"),
("        private void Paint(bool interactable)\n","        private bool DarkLabel => lookStyle == UiButtonStyle.Buy ? buy.IsSet : lookStyle == UiButtonStyle.Secondary ? lightSecondary\n            : lookStyle == UiButtonStyle.Tab && tab.IsSet && chosen;\n\n        private void Paint(bool interactable)\n"),
("                Color c = off ? offLabelColor : buying ?","                bool dark = DarkLabel;\n                Color c = off ? offLabelColor : dark ?"),
("offLabelLook : buying && buyLabelLook","offLabelLook : dark && buyLabelLook"),
("SetStuck(chosen || off)","SetStuck(off || (chosen && !(lookStyle == UiButtonStyle.Tab && tab.IsSet)))"),
("                default: s = primary; break;","                case UiButtonStyle.Tab: s = tab.IsSet ? tab : accent; break;\n                case UiButtonStyle.Choice: s = choice.IsSet ? choice : secondary; break;\n                default: s = primary; break;"),
)
ed(U+'ProfilePanel.cs',("true, open ? UiButtonStyle.Accent : UiButtonStyle.Secondary)","true, UiButtonStyle.Tab)"))
ed(U+'RoutePanel.cs',("map.SetMode(RouteMode.PingPong), true, UiButtonStyle.Secondary)","map.SetMode(RouteMode.PingPong), true, UiButtonStyle.Choice)"),("map.SetMode(RouteMode.Loop), true, UiButtonStyle.Secondary)","map.SetMode(RouteMode.Loop), true, UiButtonStyle.Choice)"))
ed('Data/UiTheme.cs',
("        [Tooltip(\"Everyday buttons.\")]\n","        [Tooltip(\"Everyday buttons: the light one, with a dark label.\")]\n"),
("        [Tooltip(\"Opens something: research, other panels, the chosen tab.\")]\n        public UiStates buttonOpen;\n","        [Tooltip(\"Opens another place, pointed like a signpost: research, other windows.\")]\n        public UiStates buttonOpen;\n        [Tooltip(\"Tab of a window. Pressed = the open one.\")]\n        public UiStates buttonTab;\n        [Tooltip(\"Filters, choices and switches, with round ends. Pressed = switched on.\")]\n        public UiStates buttonChoice;\n"))
s=''.join('            ("%s.%s", ExtrasDir + "/%s_%s.png", null),\n'%(f,a.lower(),n,a) for f,n in(('buttonOpen','ButtonSign'),('buttonTab','ButtonTab'),('buttonChoice','ButtonChoice')) for a in('Normal','Hover','Pressed'))
ed('Editor/WidgetHudBuilder.cs',
*[('            ("buttonNeutral.%s", KitDir + "/Buttons.png", "Buttons_%d"),\n'%(a,i),'            ("buttonNeutral.%s", KitDir + "/Buttons.png", "Buttons_%d"),\n'%(a,i+12)) for i,a in enumerate(('normal','hover','pressed'))],
*[('            ("buttonOpen.%s", KitDir + "/Buttons.png", "Buttons_%d"),\n'%(a,i+3),s if i==0 else '') for i,a in enumerate(('normal','hover','pressed'))])
ed('Editor/WidgetHudBuilder.Prefabs.cs',
("                theme.buttonBuy, theme.textOnBuy, InkMaterial(Ink.Plain, Face.Head));\n            return ub;","                theme.buttonBuy, theme.textOnBuy, InkMaterial(Ink.Plain, Face.Head));\n            ub.ConfigureRoles(theme.buttonNeutral, theme.buttonOpen, theme.buttonTab, theme.buttonChoice);\n            return ub;"))
