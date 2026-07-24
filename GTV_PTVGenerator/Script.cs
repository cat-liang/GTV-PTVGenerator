using System;
using System.Linq;
using System.Windows;
using System.Runtime.CompilerServices;
using VMS.TPS.Common.Model.API;
using VMS.TPS.Common.Model.Types;
using System.Windows.Controls;
using System.Windows.Input;

[assembly: ESAPIScript(IsWriteable = true)]

namespace VMS.TPS
{
    public class Script
    {
        public Script() { } // constructor

        // variables
        private Patient _patient;
        private StructureSet _structureSet;
        private TextBox _numPairsTB;
        private Button _generatePairsButton;
        private Window _window;

        [MethodImpl(MethodImplOptions.NoInlining)]
        public void Execute(ScriptContext context, System.Windows.Window window)
        {
            try
            {
                ValidatePatient(context);
                ValidatePlan(context);
                ValidateStructureSet(context);

                // retrieve patient & plan info
                _patient = GetPatient(context);
                _structureSet = GetStructureSet(context);

                #region UI
                _numPairsTB = new TextBox
                {
                    Width = 60,
                    VerticalContentAlignment = VerticalAlignment.Center
                };
               
                _generatePairsButton = new Button
                {
                    Content = "Generate pairs",
                    Padding = new Thickness(10),
                    Cursor = Cursors.Hand,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Width = 260,
                    Margin = new Thickness(20)
                };
                _generatePairsButton.Click += GeneratePairs_Click;

                StackPanel spMain = new StackPanel
                {
                    Orientation = Orientation.Vertical,
                    Margin = new Thickness(20),
                    HorizontalAlignment = HorizontalAlignment.Center
                };

                StackPanel spNumStructures = new StackPanel()
                {
                    Orientation = Orientation.Horizontal,
                    Margin = new Thickness(0, 10, 0, 0)
                };
                spNumStructures.Children.Add(new TextBlock
                {
                    Text = "Enter the number of GTV/PTV pairs to generate: ",
                    Width = 275,
                    Margin = new Thickness(0, 0, 10, 0)
                });
                spNumStructures.Children.Add(_numPairsTB);

                spMain.Children.Add(spNumStructures);
                spMain.Children.Add(_generatePairsButton);

                _window = window;
                window.FontFamily = new System.Windows.Media.FontFamily("Calibri");
                window.FontSize = 14;
                window.WindowStartupLocation = WindowStartupLocation.CenterScreen;
                window.Content = spMain;
                window.SizeToContent = SizeToContent.WidthAndHeight;

                #endregion UI
            } // try
            catch (Exception ex)
            {
                throw new ApplicationException("An error occurred while executing the script.", ex);
            } // catch

        } // Execute()


        #region helper methods

        #region validators
        private void ValidatePlan(ScriptContext context)
        {
            if (context.PlanSetup == null)
            {
                throw new ApplicationException("No plan is currently open. Please open a plan and try again.");
            }
        } // ValidatePlan()

        private void ValidatePatient(ScriptContext context)
        {
            if (context.Patient == null)
            {
                throw new ApplicationException("No patient is currently open. Please open a patient and try again.");
            }
        } // ValidatePatient()

        private void ValidateStructureSet(ScriptContext context)
        {
            if (context.StructureSet == null)
            {
                throw new ApplicationException("Failed to open structure set.");
            }
        } // ValidateStructureSet()

        #endregion validators

        #region getters
        private static Patient GetPatient(ScriptContext context)
        {
            return context.Patient;
        } // GetPatient()

        private static Structure GetStructure(string structureId, StructureSet structureSet)
        {
            return structureSet.Structures.FirstOrDefault(s => s.Id == structureId);
        } // GetStructure()

        private static Structure GetBodyStructure(StructureSet structureSet)
        {
            return structureSet.Structures.FirstOrDefault(s => s.DicomType == "EXTERNAL");
        } // GetBodyStructure()

        private static StructureSet GetStructureSet(ScriptContext context)
        {
            return context.StructureSet;
        } // GetStructureSet()

        private static PlanSetup GetPlanSetup(ScriptContext context)
        {
            return context.PlanSetup;
        } // GetPlanSetup()

        #endregion getters

        private void GeneratePairs_Click(object sender, RoutedEventArgs e)
        {
            if (!int.TryParse(_numPairsTB.Text, out int numPairs))
            {
                MessageBox.Show("Please enter a valid number.");
                return;
            } // if

            try
            {
                Window progressWindow = new Window
                {
                    Title = "Processing",
                    Width = 250,
                    Height = 100,
                    ResizeMode = ResizeMode.NoResize,
                    WindowStartupLocation = WindowStartupLocation.CenterOwner,
                    Owner = _window,
                    Content = new TextBlock
                    {
                        Text = "Generating structures...",
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center
                    }
                };

                progressWindow.Show();

                progressWindow.Dispatcher.Invoke(
                    System.Windows.Threading.DispatcherPriority.Background,
                    new Action(delegate { }));

                int numGTVs = CountExistingStructures(_structureSet, "GTV");
                int numPTVs = CountExistingStructures(_structureSet, "PTV");

                int baseline = Math.Max(numGTVs, numPTVs); // in case there are already a number of GTVs/PTVs,
                                                           // don't wanna create ones with the same ID
                _patient.BeginModifications();

                for (int i = (1 + baseline); i <= (numPairs + baseline); i++)
                {
                    string IDstring;
                    if (i < 10)
                    {
                        IDstring = "0" + i.ToString();
                    } else
                    {
                        IDstring = i.ToString();
                    } // if else
                    
                    if (_structureSet.CanAddStructure("GTV", $"GTV_{IDstring}") && _structureSet.CanAddStructure("PTV", $"PTV_{IDstring}"))
                    {
                        Structure GTV = _structureSet.AddStructure("GTV", $"GTV_{IDstring}");
                        Structure PTV = _structureSet.AddStructure("PTV", $"PTV_{IDstring}");

                        GTV.Color = System.Windows.Media.Colors.Cyan;
                        PTV.Color = System.Windows.Media.Colors.Red;

                        if (!GTV.CanConvertToHighResolution())
                        {
                            throw new ApplicationException($"Cannot convert {GTV.Id} to high resolution structure.");
                        }
                        else
                        {
                            GTV.ConvertToHighResolution();
                        } // if else

                        if (!PTV.CanConvertToHighResolution())
                        {
                            throw new ApplicationException($"Cannot convert {PTV.Id} to high resolution structure.");
                        }
                        else
                        {
                            PTV.ConvertToHighResolution();
                        } // if else
                    }
                    else
                    {
                        throw new ApplicationException($"Cannot add structures. Selected structure set: {_structureSet.Id}");
                    } // if else    

                } // for

                MessageBox.Show($"{numPairs} pairs successfully generated.");

                // close window
                _window.Close();

            } // try

            catch (Exception ex)
            {
                throw new ApplicationException("Error generating structures.", ex);
            } // catch

        } // GeneratePairs_Click()

        private int CountExistingStructures(StructureSet ss, string dicomType)
        {
            int numStructures = 0;
            foreach (Structure s in ss.Structures)
            {
                if (s.DicomType == dicomType)
                {
                    numStructures++;
                } // if

            } // foreach

            return numStructures;
        } // CountExistingStructures()

        #endregion helper methods
    } // class Script
} // namespace VMS.TPS