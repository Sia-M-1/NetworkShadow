using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Windows.Forms;

namespace NetworkShadow
{
    public class SoundButton
    {
        private static Image _on; 
        private static Image _off; 
        private static bool _isOn = true;

        public static void Init(Image onImage, Image offImage) 
        { 
            _on = onImage;
            _off = offImage; 
        }
        public static void Apply(Button btn) 
        { 
            btn.BackgroundImage = _isOn ? _on : _off; btn.BackgroundImageLayout = ImageLayout.Zoom; 
            btn.FlatStyle = FlatStyle.Flat; 
            btn.FlatAppearance.BorderSize = 0; 
            btn.Click += (s, e) => 
            { 
                _isOn = !_isOn; 
                btn.BackgroundImage = _isOn ? _on : _off; 
            }; 
        }
    }
}
