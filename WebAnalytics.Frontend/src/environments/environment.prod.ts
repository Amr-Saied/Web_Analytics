export const environment = {
  production: true,
  // Empty API URL for Docker: Nginx will proxy /api requests to the backend container
  // For AWS/external deployments, replace with your actual API URL (e.g., 'https://api.example.com')
  apiUrl: '',
};
