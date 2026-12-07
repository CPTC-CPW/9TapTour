using NineTapTour.Core.Export;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using NineTapTour.Database;
using NineTapTour.Helpers;
using NineTapTour.Core.Calculations;
using System.Drawing.Printing;
using System.Data;
using NineTapTour.Core.Abstractions;
using NineTapTour.Core.Entities;
using NineTapTour.Core.Import;
using NineTapTour.Core.Models;
using NineTapTour.Core.Printing;
using NineTapTour.Core.Repositories;
using NineTapTour.Services;

namespace NineTapTour.Forms;

public partial class FrmMemberData : Form
{
    private readonly IFormFactory formFactory;
    private readonly IMemberRepository memberRepository;
    private readonly IPlayerHistoryRepository playerHistoryRepository;
    private readonly ITournamentRepository tournamentRepository;
    private readonly IMemberImportService memberImportService;
    private readonly IMessageService messageService;

    private Member currentMem;

    /// <summary>
    /// Opens the "Member Data" Form.
    /// </summary>
    public FrmMemberData(IFormFactory formFactory, IMemberRepository memberRepository, IPlayerHistoryRepository playerHistoryRepository, ITournamentRepository tournamentRepository, IMemberImportService memberImportService, IMessageService messageService)
    {
        this.formFactory = formFactory;
        this.memberRepository = memberRepository;
        this.playerHistoryRepository = playerHistoryRepository;
        this.tournamentRepository = tournamentRepository;
        this.memberImportService = memberImportService;
        this.messageService = messageService;

        InitializeComponent();
        txtMiddleInitial.MaxLength = 1;
    }

    /// <summary>
    /// Updates information in the "Member Data" form.
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private void MemberDataForm_Load(object sender, EventArgs e)
    {
        this.WindowState = FormWindowState.Maximized;

        //finds all Controls and change BackColor of each control color when 
        //the control is on focus
        foreach (Control ctrl in this.Controls)
        {
            ChangeBackColorOnFocus(ctrl);                
        }

        UpdateMemberInfo();
    }
    
    /// <summary>
    /// finds all Controls and change BackColor of each control color when the control is on 
    /// focus and checks if that control has a child and changes the child control color onFocus
    /// and changes back to origin back color when LostFocus
    /// </summary>
    /// <param name="ctrl"></param>
    private void ChangeBackColorOnFocus(Control ctrl)
    {
        ctrl.GotFocus += Ctrl_GotFocus;
        ctrl.LostFocus += Ctrl_LostFocus;
        if (ctrl.HasChildren)
        {
            foreach (Control childCtrl in ctrl.Controls)
            {
                ChangeBackColorOnFocus(childCtrl);
            }
        }
    }

    /// <summary>
    /// The controller back color is set back to origin color set in the properties
    /// when LostFocus method is called
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private void Ctrl_LostFocus(object sender, EventArgs e)
    {
        var ctrl = sender as Control;
        if (ctrl.Tag is Color color)
            ctrl.BackColor = color;
    }

    /// <summary>
    /// Method to change controller BackColor when GotFocus method is called
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private void Ctrl_GotFocus(object sender, EventArgs e)
    {
        var ctrl = sender as Control;
        ctrl.Tag = ctrl.BackColor;            
        ctrl.BackColor = Color.Yellow;
    }

    /// <summary>
    /// Finds "Member Number" in the database and populates the "Member Data" form.
    /// If that "Member Number" is not assigned then display error box.
    /// </summary>
    public void UpdateMemberInfo()
    {
        lblLastNameValidation.Visible = false;
        lblFirstNameValidation.Visible = false;
        lblAverageValidation.Visible = false;
        lblDateJoinedValidation.Visible = false;
        lblLastPaymentValidation.Visible = false;
        txtLastPayment.BackColor = SystemColors.Control;

        //set all member info group control background colors
        foreach (Control c in grpMemberInfo.Controls)
        {
            c.BackColor = Color.White;
        }

		foreach(Control d in panel5.Controls)
		{
			d.BackColor = Color.LightGray;
		}

        int highestMemberNumber = memberRepository.GetLastMemberNumber();

        // set txtMemberNumber.Text back to one if there is no one
        if (highestMemberNumber == 0)
        {
            txtMemberNumber.Text = "1";
        }

        currentMem = memberRepository.GetMember(Convert.ToInt32(txtMemberNumber.Text));
        PlayerHistoryViewModel mostRecent = playerHistoryRepository.GetMostRecentTournament(currentMem.Number);
        if (mostRecent != null)
        {
            txt30GameAvg.Text = Convert.ToInt16(mostRecent.trueAVG).ToString();
        }
        else
        {
            txt30GameAvg.Text = 0.ToString();
        }
        txtAverage.Text = (currentMem.Average ?? 0).ToString();
        txtBonus.Text = currentMem.Bonus.ToString();

        if (currentMem.Id == 0)
        {
            currentMem = new Member
            {
                Number = Convert.ToInt32(txtMemberNumber.Text)
            };

            // Personal Info
            txtMemberNumber.Text = currentMem.Number.ToString();
            txtLastName.Text = "";
            txtFirstName.Text = "";
            txtMiddleInitial.Text = "";
            txtDOB.Text = "";
            txtSSN.Text = "";

            // Postal Address
            txtAddress.Text = "";
            txtCity.Text = "";
            txtState.Text = "";
            txtZip.Text = "";

            // Contact Info
            txtEmail.Text = "";
            txtPhone.Text = "";
            txtPhone2.Text = "";

            // Score Info
            txtAverage.Text = "";
            txtHandicap.Text = "";
            txtBonus.Text = "";

            // Misc. Info
            txtDateJoined.Text = "";
            txtDateJoined.Text = "";
            txtMoneyEarned.Text = "";
            txtNotes.Text = "";
            txtReferrals.Text = "";

    
            foreach (var check in grpStatus.Controls.OfType<RadioButton>())
            {
                check.Checked = false;
            }

            foreach (var check in grpGender.Controls.OfType<RadioButton>())
            {
                check.Checked = false;
            }

            chbLifetime.Checked = false;
            txtLastPayment.Text = "";
            txtPaidTo.Text = "";
        }
        else
        {
            // Personal Info
            txtMemberNumber.Text = currentMem.Number.ToString();
            txtLastName.Text = currentMem.LastName;
            txtFirstName.Text = currentMem.FirstName;
            txtMiddleInitial.Text = currentMem.MiddleInitial;

            if(currentMem.DateOfBirth != null)
            {
                txtDOB.Text = currentMem.DateOfBirth.Value.ToString("MM/dd/yyyy");
            }

            txtSSN.Text = currentMem.SSN;

            // Postal Address
            txtAddress.Text = currentMem.Street;
            txtCity.Text = currentMem.City;
            txtState.Text = currentMem.State;
            txtZip.Text = currentMem.PostalCode;

            // Contact Info
            txtEmail.Text = currentMem.Email;
            txtPhone.Text = currentMem.PrimaryPhone;
            txtPhone2.Text = currentMem.SecondaryPhone;

            // Score Info         
            /********************************************************************************
            updates the form's handicap even when the finalize tournament button is clicked
            -also updates the currentMem's handicap, so when the tournnament gets it, it is the right handicap
            *********************************************************************************/
            try
            {
                currentMem.Handicap = Core.Calculations.TournamentCalculations.CalculateHandicapPins((currentMem.Average.Value));
            }
            catch
            {
                currentMem.Handicap = Core.Calculations.TournamentCalculations.CalculateHandicapPins((0));
            }

            txtHandicap.Text = currentMem.Handicap.ToString(); 

            /********************************************************************************/
            txtBonus.Text = currentMem.Bonus.ToString();

            // Misc. Info
            if (currentMem.DateOfBirth.HasValue)
            {
                txtDOB.Text = currentMem.DateOfBirth.Value.ToString("MM/dd/yyyy");
            }
            else
            {
                txtDOB.Text = "";
            }

            if (currentMem.JoinDate.HasValue)
            {
                txtDateJoined.Text = currentMem.JoinDate.Value.ToString("MM/dd/yyyy");
            }
            else
            {
                txtDateJoined.Text = "";
            }

            if (currentMem.RejoinDate.HasValue)
            {
                txtRejoinDate.Text = currentMem.RejoinDate.Value.ToString("MM/dd/yyyy");
            }
            else
            {
                txtRejoinDate.Text = "";
            }

            if (currentMem.LastBowled.HasValue)
            {
                txtLastBowled.Text = currentMem.LastBowled.Value.ToString("MM/dd/yyyy");
            }
            else
            {
                txtLastBowled.Text = "";
            }

            txtMoneyEarned.Text = currentMem.MoneyEarned.ToString("C");
            txtNotes.Text = currentMem.Notes;

            if (currentMem.Referrals == null)
            {
                txtReferrals.Text = "0";
            }
            else
            {
                txtReferrals.Text = currentMem.Referrals.ToString();
            }

            chbSenior.Checked = currentMem.IsSenior;

            if (currentMem.IsActive)
            {
                rdoActive.Checked = true;
            }
            else
            {
                rdoInActive.Checked = true;
            }

            if (currentMem.Gender == MemberGenders.Female)
            {
                rdoFemale.Checked = true;
            }
            else
            {
                rdoMale.Checked = true;
            }

            chbLifetime.Checked = currentMem.IsLifetimeMember;

            if (currentMem.LastPayment.HasValue)
            {
                txtLastPayment.Text =
                    currentMem.LastPayment.Value.ToString("MM/dd/yyyy");

                UpdatePaidThrough();
            }
            else
            {
                txtLastPayment.Text = "";
                txtPaidTo.Text = "";
                lblPaymentInfo.Visible = false;
            }                

            currentMem.MoneyEarned = 
                playerHistoryRepository.GetTotalMoneyWon(currentMem.Number);

            txtMoneyEarned.Text = currentMem.MoneyEarned.ToString("C");
        }
    }           

    /// <summary>
		/// This method creates validation for the input boxes on the Member Info page
    /// by highlighting required fields.
		/// </summary>
		/// <returns></returns>
    public bool IsValidTextboxes()
    {
			bool valid = true;

        // validate average textbox for being between 1-300
        if (!ValidationHelper.IsAverageValid(txtAverage.Text))
        {
            lblAverageValidation.Visible = true;
            txtAverage.Clear();
            txtAverage.BackColor = Color.LightPink;
            valid = false;
        }
        else
        {
            txtAverage.BackColor = SystemColors.Control;
        }

        // validate lastname textbox
        if (String.IsNullOrWhiteSpace(txtLastName.Text))
        {
            lblLastNameValidation.Visible = true;
            txtLastName.Clear();
            txtLastName.BackColor = Color.LightPink;
            valid = false;
        }
        else
        {
            txtLastName.BackColor = SystemColors.Control;
        }

        // validate first name textbox
        if (String.IsNullOrWhiteSpace(txtFirstName.Text))
        {
            lblFirstNameValidation.Visible = true;
            txtFirstName.Clear();
            txtFirstName.BackColor = Color.LightPink;
            valid = false;
        }
        else
        {
            txtFirstName.BackColor = SystemColors.Control;
        }

        // validate dateJoined textbox
        if (!ValidationHelper.IsDateTimeValid(txtDateJoined.Text))
        {
            lblDateJoinedValidation.Visible = true;
            txtDateJoined.BackColor = Color.LightPink;
            valid = false;
        }

        // validate DOB textbox: optional, but when entered it needs a full 4-digit year
        // and can't be in the future
        if(String.IsNullOrWhiteSpace(txtDOB.Text))
        {
            txtDOB.BackColor = SystemColors.Control;
        }
        else if(!IsCompletePastDate(txtDOB))
        {
            lblDOBValidation.Visible = true;
            txtDOB.BackColor = Color.LightPink;
            valid = false;
        }

        // validate last payment textbox the same way, so a partly typed date isn't
        // saved as no payment. Lifetime members keep their 9999 date and the box is disabled.
        if (chbLifetime.Checked || String.IsNullOrWhiteSpace(txtLastPayment.Text))
        {
            txtLastPayment.BackColor = SystemColors.Control;
        }
        else if (!IsCompletePastDate(txtLastPayment))
        {
            lblLastPaymentValidation.Visible = true;
            txtLastPayment.BackColor = Color.LightPink;
            valid = false;
        }
        return valid;
    }

    /// <summary>
    /// True when every digit of the MM/DD/YYYY mask is filled in with a real date
    /// from 1900 through today.
    /// </summary>
    private static bool IsCompletePastDate(MaskedTextBox dateBox)
    {
        return dateBox.MaskCompleted
            && ValidationHelper.IsDateTimeValid(dateBox.Text)
            && DateTime.Parse(dateBox.Text) <= DateTime.Today;
    }

    /// <summary>
    /// Saves the information entered in the "Member Data" form.
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private void BtnSave_Click(object sender, EventArgs e)
    {
        SaveMemberData();
    }

    /// <summary>
    /// If data is valid, member is saved to the database.
    /// If data is invalid, invalid data is highlighted on the form
    /// </summary>
    /// <returns>Returns true if all required field are filled out</returns>
    public bool SaveMemberData()
    {
        bool isValid = IsValidTextboxes();
        // checks validation then runs the rest of the 
        // btnSave_Click and adds a member into the database.
        if (isValid)
        {
            //create temporary member for validation
            Member temp = new()
            {
                Number = Convert.ToInt32(txtMemberNumber.Text),
                IsActive = rdoActive.Checked,
                JoinDate = DateTime.Parse(txtDateJoined.Text),

                // Personal Info
                LastName = txtLastName.Text,
                FirstName = txtFirstName.Text,
                MiddleInitial = txtMiddleInitial.Text
            };
            if (!String.IsNullOrWhiteSpace(txtDOB.Text))
            {
                temp.DateOfBirth = DateTime.Parse(txtDOB.Text);
            }
            temp.SSN = txtSSN.Text;
            temp.Gender = (rdoFemale.Checked) ? MemberGenders.Female : MemberGenders.Male;

            //if member was born more than 50 years ago, then member is a senior. If member is a senior, check the isSenior checkbox and set temp.IsSenior to true
            if (temp.DateOfBirth.HasValue)
            {
                DateTime senior = DateTime.Now.AddYears(-50);
                chbSenior.Checked = senior >= temp.DateOfBirth.Value;
            }
            temp.IsSenior = chbSenior.Checked;

        

            // Postal Address
            temp.Street = txtAddress.Text;
            temp.City = txtCity.Text;
            temp.State = txtState.Text;
            temp.PostalCode = txtZip.Text;

            // Contact Info
            temp.Email = txtEmail.Text;
            temp.PrimaryPhone = txtPhone.Text;
            temp.SecondaryPhone = txtPhone2.Text;

            // Score Info
            if (Int32.TryParse(txtAverage.Text, out int leagueAverage))
            {
                temp.Average = leagueAverage;
            }
            else
            {
                temp.Average = 0;
            }

            temp.Handicap = 
                Core.Calculations.TournamentCalculations.CalculateHandicapPins(temp.Average.Value);
            
            // Misc. Info
            if (!String.IsNullOrWhiteSpace(txtRejoinDate.Text))
            {
                if (DateTime.TryParse(txtRejoinDate.Text, out DateTime date))
                {
                    temp.RejoinDate = date;
                }
            }
            else
            {
                temp.RejoinDate = null;
            }

            if (!String.IsNullOrWhiteSpace(txtLastBowled.Text))
            {
                if (DateTime.TryParse(txtLastBowled.Text, out DateTime date))
                {
                    temp.LastBowled = date;
                }
            }
            else
            {
                temp.LastBowled = null;
            }

            temp.MoneyEarned = currentMem.MoneyEarned;
            temp.Notes = txtNotes.Text;

            temp.Referrals = (txtReferrals.Text) == string.Empty ? 0 : 
                Convert.ToInt32(txtReferrals.Text);

            if (!String.IsNullOrWhiteSpace(txtLastPayment.Text))
            {
                if (DateTime.TryParse(txtLastPayment.Text, out DateTime date))
                {
                    temp.LastPayment = date;
                }
            }
            else
            {
                temp.LastPayment = null;
            }

            temp.IsLifetimeMember = chbLifetime.Checked;

            // check to see if memberId exists before putting it in 
            // current selected regions database
            if (memberRepository.MemberExists(temp))
            {
                temp.Id = memberRepository.GetMemberIdByNumber(temp.Number);
            }
            else
            {
                temp.Number = memberRepository.GetLastMemberNumber() + 1;
                txtMemberNumber.Text = temp.Number.ToString();
            }

            //Set average for the new member
            PlayerHistoryViewModel mostRecent = playerHistoryRepository.GetMostRecentTournament(currentMem.Number);
            if (mostRecent != null)
            {   // sets the average to that of their last adjusted average
                if (Convert.ToInt32(txtAverage.Text) == mostRecent.AVG)
                {
                    txtAverage.Text = mostRecent.AVG.ToString();
                    temp.Average = mostRecent.AVG;       
                }
                else
                {   // catches if director wants to change their average 
                    // manually regardless of there player history
                    temp.Average = Convert.ToInt32(txtAverage.Text);
                }
                txt30GameAvg.Text = mostRecent.trueAVG.ToString();
            }
            else if (txtAverage.Text == "")
            {
                txtAverage.Text = 0.ToString();
                txt30GameAvg.Text = 0.ToString();
                temp.Average = 0;
            }
            else
            {
                temp.Average = Convert.ToInt16(txtAverage.Text);
                txtAverage.Text = temp.Average.ToString();
                txt30GameAvg.Text = 0.ToString();
            }
            temp.Bonus = (txtBonus.Text == string.Empty) ? 0 :
                    Convert.ToInt16(txtBonus.Text);

            // Adds Member to Database
            if (!Int32.TryParse(txtBonus.Text, out int tempBonusPins)) {
                tempBonusPins = 0;
            }

            if (tempBonusPins >= 0 && tempBonusPins <= 5)
            {
                temp.Bonus = tempBonusPins;
            }
            else
            {
                isValid = false;
                MessageBox.Show("Bonus pins is invalid!");
                txtBonus.BackColor = Color.LightPink;
            }

            // New bowlers pay when they join: with no payment entered and no game history,
            // the last payment defaults to the join date
            temp.LastPayment = MembershipDues.DefaultLastPayment(temp.LastPayment, temp.JoinDate,
                temp.IsLifetimeMember, hasGameHistory: mostRecent != null);

            if (isValid)
            {
                memberRepository.AddOrUpdateMember(temp);
                #if DEBUG
                    MessageBox.Show("Member saved");
                #endif
                UpdateMemberInfo();
            }
            
        }

        return isValid;
    }

    /// <summary>
    /// Displays the previous "Member Number"'s information when 
    /// the left arrow button is clicked.
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private void BtnArrowLeft_Click(object sender, EventArgs e)
    {
        //cursor begins when arrow is clicked
        Cursor.Current = Cursors.WaitCursor;
        int? firstMemberNumber = memberRepository.GetFirstMemberNumber();
        if (firstMemberNumber == null || currentMem.Number <= firstMemberNumber)
        {
            //turns loading cursor off.
            Cursor.Current = Cursors.Default;
            MessageBox.Show(@"Beginning of file.", @"Notice");
        }
        else
        {
            txtMemberNumber.Text = (currentMem.Number - 1).ToString();
            UpdateMemberInfo();

            //turns loading cursor off
            Cursor.Current = Cursors.Default;
        }
    }

    /// <summary>
    /// Displays the next "Member Number"'s information when the right 
    /// arrow button is clicked.
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private void BtnRightArrow_Click(object sender, EventArgs e)
    {
        //turns on a loading cursor while new bowler is loaded.
        Cursor.Current = Cursors.WaitCursor;
        int memberCount = memberRepository.GetLastMemberNumber();
        if (memberCount == 0 ||
            currentMem.Number >= memberCount)
        {
            //turns loading cursor off.
            Cursor.Current = Cursors.Default;
            MessageBox.Show(@"End of file.", @"Notice");
        }
        else
        {
            txtMemberNumber.Text = (currentMem.Number + 1).ToString();
            UpdateMemberInfo();
            //turns loading cursor off.
            Cursor.Current = Cursors.Default;
        }
    }

    /// <summary>
    /// If "New" record button is clicked with invalid data for current member, UI will show error messages
    /// and form will not be cleared. If data is valid for current member, the form will be cleared
    /// and the new bowler can be entered
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private void BtnNew_Click(object sender, EventArgs e)
    {
        if (SaveMemberData())
        {
            // Form controls are destroyed and recreated
            Controls.Clear();
            InitializeComponent();

            //finds all Controls and change BackColor of each control color when 
            //the control is on focus
            foreach (Control ctrl in this.Controls)
            {
                ChangeBackColorOnFocus(ctrl);
            }

            txtRejoinDate.Text = "";
            txtDateJoined.Text = DateTime.Now.ToString("MM/dd/yyyy");
            txtLastBowled.Text = DateTime.Now.ToString("MM/dd/yyyy");
            txtLastPayment.Text = "";
            txtDOB.Text = "";

            //get latest member number, or set to 1 if no members in database
            int nextMemberNumber = memberRepository.GetLastMemberNumber() + 1;
            txtMemberNumber.Text = nextMemberNumber.ToString();

            currentMem = new Member
            {
                Number = nextMemberNumber
            };

            // on new player button select this focuses on the last name texbox 
            // that way user does not have to use the mouse to reclick when 
            // adding a new player
            txtLastName.Focus();
        }
    }

    /// <summary>
    /// Brings up the first "Member Number".
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private void BtnFirstRecord_Click(object sender, EventArgs e)
    {
        try
        {
            int? firstMemberNumber = memberRepository.GetFirstMemberNumber();
            if (firstMemberNumber == null)
            {
                MessageBox.Show("There are no Members yet");
                return;
            }
            txtMemberNumber.Text = firstMemberNumber.ToString();
            UpdateMemberInfo();
        }
        catch
        {
            MessageBox.Show("There are no Members yet");
        }
    }

    /// <summary>
    /// Brings up the last "Member Number".
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private void BtnLastRecord_Click(object sender, EventArgs e)
    {
        txtMemberNumber.Text = memberRepository.GetLastMemberNumber().ToString();
        UpdateMemberInfo();
    }
    

    /// <summary>
    /// Opens SearchForm to search members. If member is found, updates Member Form to display that member's info
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private void BtnMemberSearch_Click(object sender, EventArgs e)
    {
        FrmSearch SearchForm = formFactory.Create<FrmSearch>();
        SearchForm.ShowDialog();

        if (SearchForm.searchResult > 0)
        {
            txtMemberNumber.Text = SearchForm.searchResult.ToString();
            UpdateMemberInfo();
        }
    }

    // takes a list of no player history, this list would stack on 
    // top of thew original data on the form finalize page
    private void BtnStats_Click(object sender, EventArgs e)
    {
        FrmStats p = formFactory.Create<FrmStats>(currentMem.Number, currentMem.FirstName +
            currentMem.LastName + currentMem.MiddleInitial, currentMem);
        p.ShowDialog();
    }

    /// <summary>
    /// Opens the member's other earnings: cash won with no tournament entry, such
    /// as satellites and career totals from before the legacy books.
    /// </summary>
    private void BtnOtherEarnings_Click(object sender, EventArgs e)
    {
        if (currentMem == null || currentMem.Id == 0)
        {
            MessageBox.Show("Look up a member first.");
            return;
        }

        using FrmOtherEarnings otherEarnings = formFactory.Create<FrmOtherEarnings>(currentMem);
        otherEarnings.ShowDialog(this);
    }

    /// <summary>
    /// Prints Average, Handicap and Bonus of a single member
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private void BtnThisRecap_Click(object sender, EventArgs e)
    {
        if (IsValidTextboxes())
        {
            //Set up components for printing
            PrintDialog printDialog = new();
            PrintDocument printDocument = new();

            //add the document to the dialog box
            printDialog.Document = printDocument;

            //add the event handler that will do the printing
            printDocument.PrintPage += new PrintPageEventHandler(SinglePrint);
            DialogResult result = printDialog.ShowDialog();

            if (result == DialogResult.OK)
            {
                printDocument.Print();
            }
        }
    }

    /// <summary>
    /// Will print all members that are marked as active in the database
    /// </summary>
    private void BtnPrintActive_Click(object sender, EventArgs e)
    {
        Print.PrintByActiveMembers(tournamentRepository.GetAllActiveMembers(), messageService);
    }

    /// <summary>
    /// Gets Member data (Name, Member Number, City, Average, Handicap and Bonus) of a single member to print
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    public void SinglePrint(object sender, PrintPageEventArgs e) 
    {
        NineTapTour.Database.Print.SinglePrint(
            PrintContentBuilder.BuildRecapCard(Convert.ToInt32(txtHandicap.Text),
                Convert.ToInt32(txtMemberNumber.Text),
                txtCity.Text,
                txtFirstName.Text,
                txtLastName.Text,
                txtAverage.Text,
                Convert.ToInt32(txtBonus.Text)),
                e);
    }

    /// <summary>
    /// Checks if lifetime member checkbox is checked. If it is, the "year membership will end" fields are hidden. If it's not, show "year membership will end" fields, and check is payment was made more than a year ago
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private void ChbLifetime_CheckedChanged(object sender, EventArgs e)
    {
        if (chbLifetime.Checked)
        {
            lblPaymentInfo.Visible = false;
            txtLastPayment.Enabled = false;
            txtPaidTo.Visible = false;
            lblPaidTo.Visible = false;
        }
        else
        {
            txtLastPayment.Enabled = true;
            txtPaidTo.Visible = true;
            lblPaidTo.Visible = true;
            UpdatePaidThrough();
        }
    }

    /// <summary>
    /// Recalculates the "membership paid thru" year as the last payment date is entered
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private void TxtLastPayment_TextChanged(object sender, EventArgs e)
    {
        lblLastPaymentValidation.Visible = false;
        UpdatePaidThrough();
    }

    /// <summary>
    /// Shows the year the last payment keeps the membership valid thru and whether a payment is due.
    /// Lifetime members have a last payment of 9999, so the paid thru year is only shown for other members.
    /// </summary>
    private void UpdatePaidThrough()
    {
        txtPaidTo.Text = !chbLifetime.Checked && TryGetLastPayment(out DateTime lastPayment)
            ? MembershipDues.PaidThroughYear(lastPayment).ToString()
            : "";
        CheckPayment();
    }

    private bool TryGetLastPayment(out DateTime lastPayment)
    {
        lastPayment = default;
        return txtLastPayment.MaskCompleted && DateTime.TryParse(txtLastPayment.Text, out lastPayment);
    }

    /// <summary>
    /// If "year membership will end" field is changed, check if payment was made more than a year ago
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private void DatePaid_ValueChanged(object sender, EventArgs e)
    {
        txtLastPayment.Text = "";
        txtPaidTo.Text = "";
        CheckPayment();
    }

    /// <summary>
    /// Checks if the membership is paid thru the current year. If it isn't, show warning label that payment is due.
    /// </summary>
    private void CheckPayment()
    {
        bool hasPayment = TryGetLastPayment(out DateTime lastPayment);
        lblPaymentInfo.Visible = !MembershipDues.IsCurrent(chbLifetime.Checked,
            hasPayment ? lastPayment : null, DateTime.Today);
    }

    /// <summary>
    /// This button imports member data from excel file
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private void BtnImportData_Click(object sender, EventArgs e)
    {
        OpenFileDialog ofdOpen = new()
        {
            Filter = FileHelper.GetExcelFilterStringForFileDialogs()
        };

        if (ofdOpen.ShowDialog() == DialogResult.OK)
        {
            ImportResult result = memberImportService.ImportMemberHistory(ofdOpen.FileName, currentMem);

            if (result.Skipped > 0)
            {
                MessageBox.Show(MemberImportService.HistoryAlreadyImportedWarning);
                return;
            }

            // Refresh score info from the values the import wrote to the member
            if (result.MostRecentTrueAverage.HasValue)
            {
                txtAverage.Text = currentMem.Average.ToString();
                txt30GameAvg.Text = Convert.ToInt32(result.MostRecentTrueAverage.Value).ToString();
                txtHandicap.Text = currentMem.Handicap.ToString();
                txtBonus.Text = currentMem.Bonus.ToString();
            }

            txtMoneyEarned.Text = currentMem.MoneyEarned.ToString("C");

            MessageBox.Show($"Import completed. {result.Added} games imported across multiple tournaments.");
        }
    }

    /// <summary>
    /// If SSN checkbox is checked, the social security number is shown, if not the social secuity number is masked with '*'
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private void ChbSocial_CheckedChanged(object sender, EventArgs e)
    {
        txtSSN.PasswordChar = chbSocial.Checked ? '\0' : '*';
    }

    
    /// <summary>
    /// The resize event for the form
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private void FrmMemberData_Resize(object sender, EventArgs e)
    {
        FormHelper.SetFlowDirection(this, flpMemberData, 1080, 730);
    }

    /// <summary>
    /// After the size of the form has been changed, it checks the pixel
    /// width and height to determine whether there needs to be scroll bars
    /// or not.
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private void FlpMemberScores_SizeChanged(object sender, EventArgs e)
    {
        FormHelper.SetFlowControlScrollBars(this, flpMemberData, 1080, 600);
    }

    private void MtxtBox_Click(object sender, EventArgs e)
    {
        FormHelper.GoToFirstIndexInTextboxIfEmpty(sender as TextBoxBase);
    }

    /// <summary>
    /// The Bonus Pins textbox is allowed to be changed in the
    /// members form
    /// </summary>
    /// <return>a new value of bonus pins</return>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private void TxtBonus_TextChanged(object sender, EventArgs e)
    {
        if (Int32.TryParse(txtBonus.Text, out int newBonusPins))
        {
            txtBonus.Text = Convert.ToInt32(newBonusPins).ToString();
        }
    }

    /// <summary>
    /// Checks IsSenior checkbox if any key is pressed (helps with data entry when tabbing through form)
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private void ChbSenior_KeyDown(object sender, KeyEventArgs e)
    {
        CheckBox currentCheckBox = sender as CheckBox;
        currentCheckBox.Checked = true;
    }

    private void TxtLastName_TextChanged(object sender, EventArgs e)
    {
        lblLastNameValidation.Visible = false;
    }

    private void TxtFirstName_TextChanged(object sender, EventArgs e)
    {
        lblFirstNameValidation.Visible = false;
    }

    private void TxtDOB_TextChanged(object sender, EventArgs e)
    {
        lblDOBValidation.Visible = false;
    }

    private void TxtAverage_TextChanged(object sender, EventArgs e)
    {
        lblAverageValidation.Visible = false;
    }

    private void RdoFemale_KeyDown(object sender, KeyEventArgs e)
    {
        RadioButton currentRadioButton = sender as RadioButton;
        currentRadioButton.Checked = true;
    }
}
