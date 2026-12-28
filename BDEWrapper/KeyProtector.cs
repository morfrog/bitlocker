using System;
using System.Management;

namespace BDEWrapper
{
	/// <summary>
	/// A wrapper of a key protector on a specific Win32_EncryptableVolume instance
	/// </summary>
	public class KeyProtector
    {
        private EncryptedDrive m_oEncryptedDrive;
        private string m_sVolumeKeyProtectorID;

        internal KeyProtector(EncryptedDrive EncryptedDrive, string VolumeKeyProtectorID)
        {
            // assign the encrypted drive object
            m_oEncryptedDrive = EncryptedDrive;
            m_sVolumeKeyProtectorID = VolumeKeyProtectorID;

            return;
        }

        /// <summary>
        /// An unsigned integer that specifies the type of the key protector.
        /// </summary>
        public virtual KeyProtectorType Type
        {
            get
            {
                ManagementBaseObject oResults;
                ManagementBaseObject oInParams = m_oEncryptedDrive.GetMethodInputParameters("GetKeyProtectorType");
                oInParams["VolumeKeyProtectorID"] = m_sVolumeKeyProtectorID;
                if (m_oEncryptedDrive.ExecuteMethod("GetKeyProtectorType", oInParams, out oResults) == OperationResults.S_OK)
                {
                    return (KeyProtectorType)((uint)oResults["KeyProtectorType"]);
                }
                return KeyProtectorType.UnknownOrOtherProtectorType;
            }
        }

        /// <summary>
        /// A unique string identifier used to manage an encrypted volume key protector.
        /// </summary>
        public string VolumeKeyProtectorID
        {
            get
            {
                return m_sVolumeKeyProtectorID;
            }
        }

        /// <summary>
        /// Reads the 48-digit recovery key of a numerical password protector. The volume must be unlocked.
        /// </summary>
        /// <param name="NumericalPassword">The recovery key; only meaningful when the result is S_OK.</param>
        /// <returns>The Win32 Return Code</returns>
        public virtual OperationResults GetNumericalPassword(out string NumericalPassword)
        {
            ManagementBaseObject oInParams = m_oEncryptedDrive.GetMethodInputParameters("GetKeyProtectorNumericalPassword");
            oInParams["VolumeKeyProtectorID"] = m_sVolumeKeyProtectorID;
            ManagementBaseObject oResults;
            OperationResults iResult = m_oEncryptedDrive.ExecuteMethod("GetKeyProtectorNumericalPassword", oInParams, out oResults);
            NumericalPassword = iResult == OperationResults.S_OK ? (string)oResults["NumericalPassword"] : null;
            return iResult;
        }

        /// <summary>
        /// Changes a PIN associated with an encrypted volume.
        /// </summary>
        /// <param name="NewPIN">A user-specified personal identification string. This string must consist of a sequence of 4 to 20 digits or, if the "Allow enhanced PINs for startup" group policy is enabled, 4 to 20 letters, symbols, spaces, or numbers.</param>
        /// <returns>The Win32 Return Code</returns>
        public OperationResults ChangePIN(string NewPIN)
        {
            // change the PIN
            ManagementBaseObject oInParams = m_oEncryptedDrive.GetMethodInputParameters("ChangePIN");
            oInParams["VolumeKeyProtectorID"] = m_sVolumeKeyProtectorID;
            oInParams["NewPIN"] = NewPIN;

            // execute the method
            ManagementBaseObject oResults;
            OperationResults iResult = m_oEncryptedDrive.ExecuteMethod("ChangePIN", oInParams, out oResults);

            // release and return
            oResults = null;
            oInParams = null;
            return iResult;
        }

        /// <summary>
        /// Deletes a given key protector for the volume.
        /// </summary>
        /// <returns>The Win32 Return Code</returns>
        public OperationResults Delete()
        {
            // delete the key protector
            ManagementBaseObject oInParams = m_oEncryptedDrive.GetMethodInputParameters("DeleteKeyProtector");
            oInParams["VolumeKeyProtectorID"] = m_sVolumeKeyProtectorID;

            // execute the method
            ManagementBaseObject oResults;
            OperationResults iResult = m_oEncryptedDrive.ExecuteMethod("DeleteKeyProtector", oInParams, out oResults);

            // release and return
            oResults = null;
            oInParams = null;
            return iResult;
        }

        /// <summary>
        /// Uses the new passphrase to obtain a new derived key.
        /// </summary>
        /// <param name="NewPassphrase">An updated string that specifies the passphrase.</param>
        /// <returns>The Win32 Return Code</returns>
        public OperationResults ChangePassphrase(string NewPassphrase)
        {
            // change the passphrase. Protection stays on throughout: suspending it would write the volume's key to disk in the clear
            ManagementBaseObject oInParams = m_oEncryptedDrive.GetMethodInputParameters("ChangePassphrase");
            oInParams["VolumeKeyProtectorID"] = m_sVolumeKeyProtectorID;
            oInParams["NewPassphrase"] = NewPassphrase;

            // execute the method
            ManagementBaseObject oResults;
            OperationResults iResult = m_oEncryptedDrive.ExecuteMethod("ChangePassphrase", oInParams, out oResults);
            if (iResult == OperationResults.S_OK)
            {
                // change the internal identifier
                m_sVolumeKeyProtectorID = (string)oResults["NewProtectorID"];
            }

            // release and return
            oResults = null;
            oInParams = null;
            return iResult;
        }
    }
}
