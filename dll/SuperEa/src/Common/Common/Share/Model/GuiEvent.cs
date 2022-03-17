using Common.Share.Model.Enums;

namespace Common.Share.Model {
    /// <summary>
    /// Container for event
    /// </summary>
    public class GuiEvent {
        public string assembly_name;
        public string form_name;
        public string el_name;
        public GuiEventType id;
        public long lparam;
        public double dparam;
        public string sparam;
    }

}
