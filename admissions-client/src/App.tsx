import { Layout } from './components/Layout';
import { ProtectedRoute } from './components/ProtectedRoute';
import { AuthProvider } from './context/AuthContext';
import { BrowserRouter, Navigate, Route, Routes } from './lib/router';
import { AdminDashboardPage } from './pages/AdminDashboardPage';
import { ApplicantDashboardPage } from './pages/ApplicantDashboardPage';
import { ApplicantProfilePage } from './pages/ApplicantProfilePage';
import { ApplicationStatusPage } from './pages/ApplicationStatusPage';
import { DocumentsUploadPage } from './pages/DocumentsUploadPage';
import { DormitoryPage } from './pages/DormitoryPage';
import { HomePage } from './pages/HomePage';
import { LoginPage } from './pages/LoginPage';
import { OcrReviewPage } from './pages/OcrReviewPage';
import { OfficerApplicationDetailPage } from './pages/OfficerApplicationDetailPage';
import { OfficerDashboardPage } from './pages/OfficerDashboardPage';
import { ProgramsCatalogPage } from './pages/ProgramsCatalogPage';
import { RegisterPage } from './pages/RegisterPage';

export function App() {
  return (
    <AuthProvider>
      <BrowserRouter>
        <Layout>
          <Routes>
            <Route path="/" element={<HomePage />} />
            <Route path="/register" element={<RegisterPage />} />
            <Route path="/login" element={<LoginPage />} />
            <Route path="/programs" element={<ProgramsCatalogPage />} />

            <Route
              path="/applicant/dashboard"
              element={
                <ProtectedRoute allowedRoles={['Applicant']}>
                  <ApplicantDashboardPage />
                </ProtectedRoute>
              }
            />
            <Route
              path="/applicant/profile"
              element={
                <ProtectedRoute allowedRoles={['Applicant']}>
                  <ApplicantProfilePage />
                </ProtectedRoute>
              }
            />
            <Route
              path="/applicant/documents"
              element={
                <ProtectedRoute allowedRoles={['Applicant']}>
                  <DocumentsUploadPage />
                </ProtectedRoute>
              }
            />
            <Route
              path="/applicant/ocr"
              element={
                <ProtectedRoute allowedRoles={['Applicant']}>
                  <OcrReviewPage />
                </ProtectedRoute>
              }
            />
            <Route
              path="/applicant/ocr/:documentId"
              element={
                <ProtectedRoute allowedRoles={['Applicant']}>
                  <OcrReviewPage />
                </ProtectedRoute>
              }
            />
            <Route
              path="/applicant/applications"
              element={
                <ProtectedRoute allowedRoles={['Applicant']}>
                  <ApplicationStatusPage />
                </ProtectedRoute>
              }
            />
            <Route
              path="/applicant/dormitory"
              element={
                <ProtectedRoute allowedRoles={['Applicant']}>
                  <DormitoryPage />
                </ProtectedRoute>
              }
            />

            <Route
              path="/officer"
              element={
                <ProtectedRoute allowedRoles={['Officer', 'Admin']}>
                  <OfficerDashboardPage />
                </ProtectedRoute>
              }
            />
            <Route
              path="/officer/applications/:id"
              element={
                <ProtectedRoute allowedRoles={['Officer', 'Admin']}>
                  <OfficerApplicationDetailPage />
                </ProtectedRoute>
              }
            />

            <Route
              path="/admin"
              element={
                <ProtectedRoute allowedRoles={['Admin']}>
                  <AdminDashboardPage />
                </ProtectedRoute>
              }
            />

            <Route path="*" element={<Navigate to="/" replace />} />
          </Routes>
        </Layout>
      </BrowserRouter>
    </AuthProvider>
  );
}

export default App;
